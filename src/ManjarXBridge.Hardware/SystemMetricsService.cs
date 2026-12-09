using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using ManjarXBridge.Core.Helpers;
using ManjarXBridge.Core.Hardware;
using ManjarXBridge.Logging;

namespace ManjarXBridge.Hardware
{
    /// <summary>
    /// Live system metrics from standard Windows performance counters and the kernel.
    /// v0.2.0 rewrite of the GPU counter logic:
    /// - "GPU Engine" utilization now only aggregates <c>engtype_3D</c> instances (the engine
    ///   type games render on) instead of the first N arbitrary instances, and the instance
    ///   list is refreshed periodically because GPU Engine instances appear/disappear with
    ///   every process. This fixes GPU utilization permanently showing "N/A".
    /// - "GPU Adapter Memory" now reads the adapter-level instances (names starting with
    ///   <c>luid_</c>) instead of arbitrary per-process instances, which fixes VRAM usage
    ///   permanently showing "N/A" and avoids double counting per-process rows.
    /// - Transient counter errors no longer permanently disable a metric.
    /// - RAM total/available and commit charge come from GlobalMemoryStatusEx (kernel), so
    ///   they never depend on WMI success.
    /// Every value is real or null. Reasons for unavailability are logged once, with detail.
    /// </summary>
    public sealed class SystemMetricsService : ISystemMetricsService
    {
        private static readonly TimeSpan InstanceRefreshInterval = TimeSpan.FromSeconds(15);
        private static readonly TimeSpan FrameRateFreshness = TimeSpan.FromSeconds(5);

        private readonly ILogger _logger;
        private readonly object _lock = new object();

        private PerformanceCounter _cpuCounter;

        private List<PerformanceCounter> _gpuEngineCounters;
        private DateTime _gpuEngineBuiltUtc;
        private List<PerformanceCounter> _vramCounters;
        private DateTime _vramBuiltUtc;

        private bool? _gpuEngineCategoryExists;
        private bool? _vramCategoryExists;
        private bool _gpuCategoryLoggedMissing;
        private bool _vramCategoryLoggedMissing;
        private bool _gpuNoInstancesLogged;
        private bool _vramNoInstancesLogged;
        private bool _cpuFailureLogged;

        private string _gameProcessName;

        private double? _measuredRealFps;
        private double? _measuredDisplayFps;
        private DateTime _measuredFpsUtc;

        public SystemMetricsService(ILogger logger)
        {
            _logger = logger;
        }

        public void SetTotalRamBytes(long? totalBytes)
        {
            // Kept for interface compatibility. RAM totals now come from the kernel
            // (GlobalMemoryStatusEx) in ReadNow, so this value is no longer required.
        }

        /// <summary>Sets the process name the per-process CPU/RAM panels monitor (e.g. game exe).</summary>
        public void SetGameProcessName(string processName)
        {
            lock (_lock)
            {
                if (!string.Equals(_gameProcessName, processName, StringComparison.OrdinalIgnoreCase))
                {
                    _gameProcessName = string.IsNullOrWhiteSpace(processName) ? null : processName;
                }
            }
        }

        /// <summary>
        /// Publishes externally measured frame rates (PresentMon capture) into live samples.
        /// Values expire after a few seconds; unmeasured stays null and the UI shows
        /// "Not measured" - the launcher never invents FPS numbers.
        /// </summary>
        public void SetMeasuredFrameRate(double? realFps, double? displayFps)
        {
            lock (_lock)
            {
                _measuredRealFps = realFps;
                _measuredDisplayFps = displayFps;
                _measuredFpsUtc = (realFps.HasValue || displayFps.HasValue) ? DateTime.UtcNow : DateTime.MinValue;
            }
        }

        public Task<MetricSample> ReadAsync()
        {
            return Task.Run(() => ReadNow());
        }

        public MetricSample ReadNow()
        {
            var sample = new MetricSample();
            ReadKernelMemory(sample);
            ReadCpu(sample);
            ReadGpu(sample);
            ReadVram(sample);
            ReadGameProcess(sample);
            ReadMeasuredFrameRate(sample);
            return sample;
        }

        // ---------- kernel memory (always available on Windows) ----------

        private void ReadKernelMemory(MetricSample sample)
        {
            var status = NativeMemoryStatus.Read();
            if (!status.IsValid)
            {
                return;
            }
            if (status.TotalPhysBytes > 0)
            {
                sample.RamTotalBytes = status.TotalPhysBytes;
                sample.RamUsedBytes = Math.Max(0, status.TotalPhysBytes - status.AvailPhysBytes);
                sample.RamUsedPercent = Math.Round(sample.RamUsedBytes.Value * 100.0 / status.TotalPhysBytes, 1);
                sample.RamAvailableBytes = status.AvailPhysBytes;
            }
            if (status.CommitLimitBytes > 0)
            {
                sample.CommitLimitBytes = status.CommitLimitBytes;
                sample.CommitBytes = status.CommitChargeBytes;
            }
        }

        // ---------- CPU ----------

        private void ReadCpu(MetricSample sample)
        {
            try
            {
                lock (_lock)
                {
                    if (_cpuCounter == null)
                    {
                        _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                        _cpuCounter.NextValue();
                        return; // first sample of a new counter is meaningless
                    }
                    var value = (double)_cpuCounter.NextValue();
                    if (value >= 0)
                    {
                        sample.CpuPercent = Math.Round(value, 1);
                    }
                }
            }
            catch (Exception ex)
            {
                // Do not permanently disable: a transient error on one read must not kill
                // the CPU panel for the whole session. Log once to avoid log spam.
                if (!_cpuFailureLogged)
                {
                    _cpuFailureLogged = true;
                    _logger?.Warn("metrics", "CPU performance counter read failed once: " + ex.Message);
                }
            }
        }

        // ---------- GPU utilization ----------

        private void ReadGpu(MetricSample sample)
        {
            try
            {
                if (_gpuEngineCategoryExists == null)
                {
                    _gpuEngineCategoryExists = SafeCategoryExists("GPU Engine");
                    if (_gpuEngineCategoryExists == false && !_gpuCategoryLoggedMissing)
                    {
                        _gpuCategoryLoggedMissing = true;
                        _logger?.Warn("metrics", "GPU utilization unavailable: the Windows \"GPU Engine\" performance counter category was not found on this system.");
                    }
                }
                if (_gpuEngineCategoryExists != true)
                {
                    return;
                }

                lock (_lock)
                {
                    if (_gpuEngineCounters == null ||
                        DateTime.UtcNow - _gpuEngineBuiltUtc > InstanceRefreshInterval)
                    {
                        _gpuEngineCounters = BuildGpuEngineCounters();
                        _gpuEngineBuiltUtc = DateTime.UtcNow;
                        if (_gpuEngineCounters.Count == 0 && !_gpuNoInstancesLogged)
                        {
                            _gpuNoInstancesLogged = true;
                            _logger?.Warn("metrics", "GPU utilization unavailable: the \"GPU Engine\" category exists but no engtype_3D instances were found. Utilization stays null until 3D work appears.");
                        }
                    }

                    double sum = 0;
                    bool anyAlive = false;
                    foreach (var counter in _gpuEngineCounters)
                    {
                        try
                        {
                            var v = counter.NextValue();
                            anyAlive = true;
                            if (v > 0)
                            {
                                sum += v;
                            }
                        }
                        catch
                        {
                            // A dead instance (process exited). Counters are rebuilt on the
                            // next refresh tick, so keep going.
                        }
                    }

                    sample.GpuCountersAvailable = anyAlive || _gpuEngineCounters.Count > 0;
                    if (sample.GpuCountersAvailable)
                    {
                        // Aggregated 3D-engine utilization across all processes, capped at 100.
                        sample.GpuPercent = Math.Round(Math.Min(100.0, sum), 1);
                    }
                }
            }
            catch (Exception ex)
            {
                // Transient: category may be rebuilding. Do not disable the metric forever.
                _logger?.Debug("metrics", "GPU Engine counter refresh failed once: " + ex.Message);
            }
        }

        /// <summary>Builds counters for every GPU Engine instance of the 3D engine type.</summary>
        private List<PerformanceCounter> BuildGpuEngineCounters()
        {
            var list = new List<PerformanceCounter>();
            try
            {
                var cat = new PerformanceCounterCategory("GPU Engine");
                foreach (var instance in cat.GetInstanceNames())
                {
                    // Instance name shape: pid_1234_luid_..._phys_0_eng_0_engtype_3D
                    if (instance == null || instance.IndexOf("engtype_3D", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    try
                    {
                        var counter = new PerformanceCounter("GPU Engine", "UtilizationPercentage", instance, true);
                        counter.NextValue(); // first read primes the counter
                        list.Add(counter);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            return list;
        }

        // ---------- VRAM usage ----------

        private void ReadVram(MetricSample sample)
        {
            try
            {
                if (_vramCategoryExists == null)
                {
                    _vramCategoryExists = SafeCategoryExists("GPU Adapter Memory");
                    if (_vramCategoryExists == false && !_vramCategoryLoggedMissing)
                    {
                        _vramCategoryLoggedMissing = true;
                        _logger?.Warn("metrics", "VRAM usage unavailable: the Windows \"GPU Adapter Memory\" counter category was not found on this system.");
                    }
                }
                if (_vramCategoryExists != true)
                {
                    return;
                }

                lock (_lock)
                {
                    if (_vramCounters == null ||
                        DateTime.UtcNow - _vramBuiltUtc > InstanceRefreshInterval)
                    {
                        _vramCounters = BuildAdapterMemoryCounters();
                        _vramBuiltUtc = DateTime.UtcNow;
                        if (_vramCounters.Count == 0 && !_vramNoInstancesLogged)
                        {
                            _vramNoInstancesLogged = true;
                            _logger?.Warn("metrics", "VRAM usage unavailable: no adapter-level (luid_) instances found under \"GPU Adapter Memory\".");
                        }
                    }

                    long sum = 0;
                    foreach (var counter in _vramCounters)
                    {
                        try
                        {
                            var v = counter.NextValue();
                            if (v > 0)
                            {
                                sum += (long)v;
                            }
                        }
                        catch
                        {
                        }
                    }

                    sample.VramCountersAvailable = _vramCounters.Count > 0;
                    if (sample.VramCountersAvailable)
                    {
                        sample.VramUsedBytes = sum;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.Debug("metrics", "GPU Adapter Memory counter refresh failed once: " + ex.Message);
            }
        }

        /// <summary>
        /// Adapter-level instances look like <c>luid_0x..._phys_0</c> and report the total
        /// dedicated usage of each adapter. Per-process instances (<c>pid_...</c>) are skipped
        /// so physical VRAM is not counted several times.
        /// </summary>
        private List<PerformanceCounter> BuildAdapterMemoryCounters()
        {
            var list = new List<PerformanceCounter>();
            try
            {
                var cat = new PerformanceCounterCategory("GPU Adapter Memory");
                foreach (var instance in cat.GetInstanceNames())
                {
                    if (instance == null || instance.StartsWith("pid_", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (instance.IndexOf("luid_", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    try
                    {
                        var counter = new PerformanceCounter("GPU Adapter Memory", "Dedicated Usage", instance, true);
                        counter.NextValue();
                        list.Add(counter);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            return list;
        }

        // ---------- per-process game metrics ----------

        private void ReadGameProcess(MetricSample sample)
        {
            string name;
            lock (_lock)
            {
                name = _gameProcessName;
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }
            try
            {
                var processes = Process.GetProcessesByName(name);
                if (processes.Length == 0)
                {
                    return;
                }
                using (var proc = processes[0])
                {
                    proc.Refresh();
                    sample.GameProcessRamBytes = proc.PrivateMemorySize64;

                    // Simple per-process CPU: sample TotalProcessorTime across two reads
                    // using the previous value cached per process id.
                    double cpuPercent;
                    if (TryProcessCpu(proc, proc.TotalProcessorTime, DateTime.UtcNow, out cpuPercent))
                    {
                        sample.GameProcessCpuPercent = Math.Round(cpuPercent, 1);
                    }
                }
            }
            catch
            {
                // Process may have exited between enumeration and read - not an error.
            }
        }

        private static readonly Dictionary<int, (TimeSpan cpu, DateTime utc)> ProcessCpuCache =
            new Dictionary<int, (TimeSpan, DateTime)>();

        private static bool TryProcessCpu(Process proc, TimeSpan currentCpu, DateTime now, out double percent)
        {
            lock (ProcessCpuCache)
            {
                (TimeSpan cpu, DateTime utc) prev;
                if (ProcessCpuCache.TryGetValue(proc.Id, out prev))
                {
                    var elapsedWall = now - prev.utc;
                    var elapsedCpu = currentCpu - prev.cpu;
                    if (elapsedWall.TotalMilliseconds > 250)
                    {
                        percent = elapsedCpu.TotalMilliseconds /
                                  (elapsedWall.TotalMilliseconds * Environment.ProcessorCount) * 100.0;
                        ProcessCpuCache[proc.Id] = (currentCpu, now);
                        return percent >= 0 && percent <= 100 * Environment.ProcessorCount;
                    }
                    percent = 0;
                    return false;
                }
                ProcessCpuCache[proc.Id] = (currentCpu, now);
                percent = 0;
                return false;
            }
        }

        // ---------- measured frame rates ----------

        private void ReadMeasuredFrameRate(MetricSample sample)
        {
            lock (_lock)
            {
                if (DateTime.UtcNow - _measuredFpsUtc <= FrameRateFreshness)
                {
                    sample.RealFps = _measuredRealFps;
                    sample.DisplayFps = _measuredDisplayFps;
                }
            }
        }

        private static bool SafeCategoryExists(string category)
        {
            try
            {
                return PerformanceCounterCategory.Exists(category);
            }
            catch
            {
                return false;
            }
        }
    }
}
