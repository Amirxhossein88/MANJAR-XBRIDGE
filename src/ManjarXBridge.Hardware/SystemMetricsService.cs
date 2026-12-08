using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using ManjarXBridge.Core.Hardware;
using ManjarXBridge.Logging;

namespace ManjarXBridge.Hardware
{
    /// <summary>
    /// Live system metrics from standard Windows performance counters.
    /// CPU/RAM are always attempted; GPU utilization and VRAM usage are only reported when the
    /// "GPU Engine" / "GPU Adapter Memory" counter categories exist (Windows 10+). When they do
    /// not, the sample fields stay null and the UI shows "Not available".
    /// </summary>
    public sealed class SystemMetricsService : ISystemMetricsService
    {
        private readonly ILogger _logger;
        private readonly object _lock = new object();

        private PerformanceCounter _cpuCounter;
        private PerformanceCounter _ramCounter;
        private List<PerformanceCounter> _gpuEngineCounters;
        private List<PerformanceCounter> _vramCounters;

        private bool _cpuFailed;
        private bool _ramFailed;
        private bool? _gpuEngineCategoryExists;
        private bool? _vramCategoryExists;

        private long? _totalRamBytes;

        public SystemMetricsService(ILogger logger)
        {
            _logger = logger;
        }

        public void SetTotalRamBytes(long? totalBytes)
        {
            lock (_lock)
            {
                _totalRamBytes = totalBytes;
            }
        }

        public Task<MetricSample> ReadAsync()
        {
            return Task.Run(() => ReadNow());
        }

        private MetricSample ReadNow()
        {
            var sample = new MetricSample();
            ReadCpu(sample);
            ReadRam(sample);
            ReadGpu(sample);
            ReadVram(sample);
            return sample;
        }

        private void ReadCpu(MetricSample sample)
        {
            if (_cpuFailed)
            {
                return;
            }
            try
            {
                lock (_lock)
                {
                    if (_cpuCounter == null)
                    {
                        _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                        _cpuCounter.NextValue();
                        return; // first sample is meaningless
                    }
                    var value = (double)_cpuCounter.NextValue();
                    if (value >= 0)
                    {
                        sample.CpuPercent = Math.Round(value, 1);
                    }
                }
            }
            catch
            {
                _cpuFailed = true;
                _logger?.Warn("metrics", "CPU performance counter unavailable.");
            }
        }

        private void ReadRam(MetricSample sample)
        {
            if (_ramFailed)
            {
                return;
            }
            try
            {
                lock (_lock)
                {
                    if (_ramCounter == null)
                    {
                        _ramCounter = new PerformanceCounter("Memory", "Available MBytes");
                        _ramCounter.NextValue();
                        return;
                    }
                    var availableMb = (float)_ramCounter.NextValue();
                    long? total;
                    lock (_lock)
                    {
                        total = _totalRamBytes;
                    }
                    if (total.HasValue && availableMb >= 0)
                    {
                        var availableBytes = (long)(availableMb * 1024.0 * 1024.0);
                        var usedBytes = Math.Max(0, total.Value - availableBytes);
                        sample.RamTotalBytes = total.Value;
                        sample.RamUsedBytes = usedBytes;
                        sample.RamUsedPercent = Math.Round(usedBytes * 100.0 / total.Value, 1);
                    }
                }
            }
            catch
            {
                _ramFailed = true;
                _logger?.Warn("metrics", "RAM performance counter unavailable.");
            }
        }

        private void ReadGpu(MetricSample sample)
        {
            try
            {
                if (_gpuEngineCategoryExists == null)
                {
                    _gpuEngineCategoryExists = SafeCategoryExists("GPU Engine");
                    if (_gpuEngineCategoryExists == false)
                    {
                        _logger?.Info("metrics", "GPU Engine counters not available; GPU utilization will show as Not available.");
                    }
                }
                if (_gpuEngineCategoryExists != true)
                {
                    return;
                }

                lock (_lock)
                {
                    if (_gpuEngineCounters == null)
                    {
                        _gpuEngineCounters = BuildCategoryCounters("GPU Engine", "UtilizationPercentage", 48);
                    }
                    double sum = 0;
                    bool any = false;
                    foreach (var counter in _gpuEngineCounters)
                    {
                        try
                        {
                            var v = counter.NextValue();
                            if (v > 0)
                            {
                                sum += v;
                                any = true;
                            }
                        }
                        catch
                        {
                        }
                    }
                    sample.GpuCountersAvailable = true;
                    if (any)
                    {
                        sample.GpuPercent = Math.Round(Math.Min(100.0, sum), 1);
                    }
                }
            }
            catch
            {
                _gpuEngineCategoryExists = false;
            }
        }

        private void ReadVram(MetricSample sample)
        {
            try
            {
                if (_vramCategoryExists == null)
                {
                    _vramCategoryExists = SafeCategoryExists("GPU Adapter Memory");
                }
                if (_vramCategoryExists != true)
                {
                    return;
                }

                lock (_lock)
                {
                    if (_vramCounters == null)
                    {
                        _vramCounters = BuildCategoryCounters("GPU Adapter Memory", "Dedicated Usage", 16);
                    }
                    double sum = 0;
                    bool any = false;
                    foreach (var counter in _vramCounters)
                    {
                        try
                        {
                            var v = counter.NextValue();
                            if (v > 0)
                            {
                                sum += v;
                                any = true;
                            }
                        }
                        catch
                        {
                        }
                    }
                    sample.VramCountersAvailable = true;
                    if (any)
                    {
                        sample.VramUsedBytes = (long)sum;
                    }
                }
            }
            catch
            {
                _vramCategoryExists = false;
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

        private static List<PerformanceCounter> BuildCategoryCounters(string category, string counterName, int limit)
        {
            var list = new List<PerformanceCounter>();
            try
            {
                var cat = new PerformanceCounterCategory(category);
                var instances = cat.GetInstanceNames();
                int added = 0;
                foreach (var instance in instances)
                {
                    if (added >= limit)
                    {
                        break;
                    }
                    try
                    {
                        var counter = new PerformanceCounter(category, counterName, instance);
                        counter.NextValue();
                        list.Add(counter);
                        added++;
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
    }
}
