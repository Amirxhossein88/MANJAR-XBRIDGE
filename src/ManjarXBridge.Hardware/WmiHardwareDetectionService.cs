using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Threading;
using System.Threading.Tasks;
using ManjarXBridge.Core.Detection;
using ManjarXBridge.Core.Hardware;
using ManjarXBridge.Core.Helpers;
using ManjarXBridge.Logging;
using Microsoft.Win32;

namespace ManjarXBridge.Hardware
{
    /// <summary>
    /// WMI-based hardware detection. Every individual query is isolated: if one source fails
    /// or returns nothing, the value is reported as Unknown with its source, never invented.
    /// Supports multiple GPUs and uses a registry fallback for VRAM where WMI uint32 caps out.
    /// </summary>
    public sealed class WmiHardwareDetectionService : IHardwareDetectionService
    {
        private readonly ILogger _logger;
        private readonly CpuUsageMonitor _cpuMonitor;

        public WmiHardwareDetectionService(ILogger logger, CpuUsageMonitor cpuMonitor = null)
        {
            _logger = logger;
            _cpuMonitor = cpuMonitor ?? new CpuUsageMonitor();
        }

        public Task<HardwareSnapshot> DetectAsync(CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                var sw = Stopwatch.StartNew();
                var snapshot = new HardwareSnapshot();

                try { DetectCpu(snapshot); }
                catch (Exception ex) { snapshot.Errors.Add("CPU: " + ex.Message); _logger?.Warn("hw", "CPU detection failed", ex); }

                try { DetectGpus(snapshot); }
                catch (Exception ex) { snapshot.Errors.Add("GPU: " + ex.Message); _logger?.Warn("hw", "GPU detection failed", ex); }

                try { DetectMemory(snapshot); }
                catch (Exception ex) { snapshot.Errors.Add("Memory: " + ex.Message); _logger?.Warn("hw", "Memory detection failed", ex); }

                try { DetectOs(snapshot); }
                catch (Exception ex) { snapshot.Errors.Add("OS: " + ex.Message); _logger?.Warn("hw", "OS detection failed", ex); }

                try { DetectDrives(snapshot); }
                catch (Exception ex) { snapshot.Errors.Add("Storage: " + ex.Message); _logger?.Warn("hw", "Storage detection failed", ex); }

                sw.Stop();
                snapshot.DetectionMs = Math.Round(sw.Elapsed.TotalMilliseconds, 1);
                _logger?.Info("hw", $"Hardware snapshot captured in {snapshot.DetectionMs} ms. GPUs: {snapshot.Gpus.Count}. Errors: {snapshot.Errors.Count}.");
                return snapshot;
            }, cancellationToken);
        }

        // ---------- CPU ----------

        private void DetectCpu(HardwareSnapshot snapshot)
        {
            var rows = SafeQuery("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor", snapshot);
            var first = rows.FirstOrDefault();
            if (first == null)
            {
                snapshot.Cpu = CpuInfo.Unknown();
                snapshot.Errors.Add("CPU: Win32_Processor returned no rows.");
                return;
            }

            var name = CollapseWhitespace(AsString(first, "Name"));
            snapshot.Cpu.Name = name != null
                ? new DetectedValue<string>(name, "WMI: Win32_Processor.Name")
                : DetectedValue<string>.Unknown("WMI: Win32_Processor.Name");

            var cores = AsNullableInt(first, "NumberOfCores");
            snapshot.Cpu.PhysicalCores = cores.HasValue
                ? new DetectedValue<int>(cores.Value, "WMI: Win32_Processor.NumberOfCores")
                : DetectedValue<int>.Unknown("WMI: Win32_Processor.NumberOfCores");

            var logical = AsNullableInt(first, "NumberOfLogicalProcessors");
            snapshot.Cpu.LogicalProcessors = logical.HasValue
                ? new DetectedValue<int>(logical.Value, "WMI: Win32_Processor.NumberOfLogicalProcessors")
                : DetectedValue<int>.Unknown("WMI: Win32_Processor.NumberOfLogicalProcessors");

            var clock = AsNullableInt(first, "MaxClockSpeed");
            snapshot.Cpu.MaxClockMHz = clock.HasValue
                ? new DetectedValue<double>(clock.Value, "WMI: Win32_Processor.MaxClockSpeed")
                : DetectedValue<double>.Unknown("WMI: Win32_Processor.MaxClockSpeed");

            var util = _cpuMonitor.ReadNow();
            snapshot.Cpu.UtilizationPercent = util.HasValue
                ? new DetectedValue<double>(Math.Round(util.Value, 1), "PerformanceCounter: Processor\\% Processor Time")
                : DetectedValue<double>.Unknown("PerformanceCounter: Processor\\% Processor Time");
        }

        // ---------- GPU ----------

        private void DetectGpus(HardwareSnapshot snapshot)
        {
            snapshot.Gpus.Clear();
            var rows = SafeQuery(
                "SELECT Name, AdapterCompatibility, DriverVersion, DriverDate, AdapterRAM, Status, PNPDeviceID FROM Win32_VideoController", snapshot);

            if (rows.Count == 0)
            {
                snapshot.Gpus.Add(GpuInfo.Unknown(0));
                snapshot.Errors.Add("GPU: Win32_VideoController returned no rows.");
                return;
            }

            int index = 0;
            foreach (var row in rows)
            {
                var gpu = new GpuInfo { Index = index };

                var name = CollapseWhitespace(AsString(row, "Name"));
                gpu.Name = name != null
                    ? new DetectedValue<string>(name, "WMI: Win32_VideoController.Name")
                    : DetectedValue<string>.Unknown("WMI: Win32_VideoController.Name");

                var vendor = AsString(row, "AdapterCompatibility");
                gpu.Manufacturer = vendor != null
                    ? new DetectedValue<string>(vendor, "WMI: Win32_VideoController.AdapterCompatibility")
                    : DetectedValue<string>.Unknown("WMI: Win32_VideoController.AdapterCompatibility");

                var driver = AsString(row, "DriverVersion");
                gpu.DriverVersion = driver != null
                    ? new DetectedValue<string>(driver, "WMI: Win32_VideoController.DriverVersion")
                    : DetectedValue<string>.Unknown("WMI: Win32_VideoController.DriverVersion");

                gpu.DriverDate = FormatDriverDate(AsString(row, "DriverDate"));

                var status = AsString(row, "Status");
                gpu.Status = status != null
                    ? new DetectedValue<string>(status, "WMI: Win32_VideoController.Status")
                    : DetectedValue<string>.Unknown("WMI: Win32_VideoController.Status");

                var pnpId = AsString(row, "PNPDeviceID");
                gpu.PnpDeviceId = pnpId != null
                    ? new DetectedValue<string>(pnpId, "WMI: Win32_VideoController.PNPDeviceID")
                    : DetectedValue<string>.Unknown("WMI: Win32_VideoController.PNPDeviceID");

                DetectVram(gpu, name);
                snapshot.Gpus.Add(gpu);
                index++;
            }
        }

        private void DetectVram(GpuInfo gpu, string adapterName)
        {
            // Preferred: registry QWORD value, which is not limited to 32 bits.
            var (regBytes, found) = RegistryGpuVramResolver.TryGetVramBytes(adapterName);
            if (found && regBytes > 0)
            {
                gpu.VramBytes = DetectedValue<long>.Fallback(regBytes, "Registry: HardwareInformation.qwMemorySize", ConfidenceLevel.Medium);
                gpu.VramNote = "Read from the display class registry key (QWORD, not capped at 4 GB). Medium confidence: driver-dependent value.";
                return;
            }

            // Fallback: WMI AdapterRAM is uint32 and wraps for large cards.
            // Win32_VideoController.AdapterRAM was not selected as nullable here on purpose;
            // query it separately so old/odd drivers cannot break the whole snapshot.
            long? adapterRam = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(adapterName))
                {
                    using (var searcher = new ManagementObjectSearcher(
                        "SELECT AdapterRAM FROM Win32_VideoController WHERE Name = '" + adapterName.Replace("'", "''") + "'"))
                    {
                        foreach (var o in searcher.Get())
                        {
                            using (o)
                            {
                                adapterRam = AsNullableLong(o, "AdapterRAM");
                                break;
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            if (adapterRam.HasValue && adapterRam.Value > 0)
            {
                var confidence = adapterRam.Value >= 3_900_000_000L ? ConfidenceLevel.Low : ConfidenceLevel.Medium;
                gpu.VramBytes = DetectedValue<long>.Fallback(adapterRam.Value, "WMI: Win32_VideoController.AdapterRAM", confidence);
                gpu.VramNote = confidence == ConfidenceLevel.Low
                    ? "WMI reports this value as uint32; cards with 4 GB or more are often capped. Treat as approximate."
                    : "Reported directly by WMI.";
                return;
            }

            gpu.VramBytes = DetectedValue<long>.Unknown("WMI AdapterRAM / Registry fallback");
            gpu.VramNote = "Neither WMI nor the registry exposed a reliable VRAM size.";
        }

        private static class RegistryGpuVramResolver
        {
            private const string DisplayClassKey =
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

            public static (long bytes, bool found) TryGetVramBytes(string adapterName)
            {
                if (string.IsNullOrWhiteSpace(adapterName))
                {
                    return (0, false);
                }
                try
                {
                    using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                    using (var classKey = baseKey.OpenSubKey(DisplayClassKey))
                    {
                        if (classKey == null)
                        {
                            return (0, false);
                        }
                        foreach (var subName in classKey.GetSubKeyNames())
                        {
                            if (subName.Length != 4 || !char.IsDigit(subName[0]))
                            {
                                continue;
                            }
                            using (var subKey = classKey.OpenSubKey(subName))
                            {
                                if (subKey == null)
                                {
                                    continue;
                                }
                                var desc = subKey.GetValue("DriverDesc") as string;
                                if (desc == null || !string.Equals(desc.Trim(), adapterName.Trim(), StringComparison.OrdinalIgnoreCase))
                                {
                                    continue;
                                }

                                var qw = subKey.GetValue("HardwareInformation.qwMemorySize");
                                var bytes = Normalize(qw);
                                if (bytes > 0)
                                {
                                    return (bytes, true);
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // Registry access is best-effort only.
                }
                return (0, false);
            }

            private static long Normalize(object raw)
            {
                try
                {
                    if (raw is long l) return l;
                    if (raw is int i) return i;
                    if (raw is uint ui) return ui;
                    if (raw is byte[] arr && arr.Length >= 8)
                    {
                        return BitConverter.ToInt64(arr, 0);
                    }
                    if (raw != null)
                    {
                        return Convert.ToInt64(raw);
                    }
                }
                catch
                {
                }
                return 0;
            }
        }

        private static DetectedValue<string> FormatDriverDate(string raw)
        {
            // WMI dates look like 20240301000000.000000-000
            if (!string.IsNullOrWhiteSpace(raw) && raw.Length >= 8)
            {
                if (DateTime.TryParseExact(raw.Substring(0, 8), "yyyyMMdd",
                    System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None,
                    out var date))
                {
                    return new DetectedValue<string>(date.ToString("yyyy-MM-dd"), "WMI: Win32_VideoController.DriverDate");
                }
            }
            return DetectedValue<string>.Unknown("WMI: Win32_VideoController.DriverDate");
        }

        // ---------- Memory ----------

        private void DetectMemory(HardwareSnapshot snapshot)
        {
            // Chain 1: WMI Win32_ComputerSystem (reported RAM, excludes some reserved regions).
            long? total = null;
            var csRows = SafeQuery("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem", snapshot);
            var cs = csRows.FirstOrDefault();
            if (cs != null)
            {
                total = AsNullableLong(cs, "TotalPhysicalMemory");
            }

            // Chain 2: kernel GlobalMemoryStatusEx. Independent of WMI; when WMI failed this
            // still gives a real, exact value instead of showing "Unknown" (v0.2.0 fix for the
            // dashboard memory card). When both agree, WMI wins (it is the documented source).
            var native = NativeMemoryStatus.Read();

            if (total.HasValue)
            {
                snapshot.Memory.TotalBytes = new DetectedValue<long>(total.Value, "WMI: Win32_ComputerSystem.TotalPhysicalMemory");
            }
            else if (native.IsValid && native.TotalPhysBytes > 0)
            {
                snapshot.Memory.TotalBytes = new DetectedValue<long>(native.TotalPhysBytes,
                    "Kernel: GlobalMemoryStatusEx.ullTotalPhys", ConfidenceLevel.Medium);
            }
            else
            {
                snapshot.Memory.TotalBytes = DetectedValue<long>.Unknown("WMI: Win32_ComputerSystem.TotalPhysicalMemory");
            }

            // Available physical memory: prefer the kernel value (fresher than WMI snapshots).
            if (native.IsValid && native.AvailPhysBytes > 0)
            {
                snapshot.Memory.AvailableBytes = new DetectedValue<long>(native.AvailPhysBytes,
                    "Kernel: GlobalMemoryStatusEx.ullAvailPhys", ConfidenceLevel.Medium);
            }
            else
            {
                long? freeKb = null;
                var osRows = SafeQuery("SELECT FreePhysicalMemory FROM Win32_OperatingSystem", snapshot);
                var os = osRows.FirstOrDefault();
                if (os != null)
                {
                    freeKb = AsNullableLong(os, "FreePhysicalMemory");
                }
                snapshot.Memory.AvailableBytes = freeKb.HasValue
                    ? new DetectedValue<long>(freeKb.Value * 1024L, "WMI: Win32_OperatingSystem.FreePhysicalMemory")
                    : DetectedValue<long>.Unknown("WMI: Win32_OperatingSystem.FreePhysicalMemory");
            }
        }

        // ---------- OS ----------

        private void DetectOs(HardwareSnapshot snapshot)
        {
            var row = SafeQuery("SELECT Caption, Version, BuildNumber, OSArchitecture FROM Win32_OperatingSystem", snapshot).FirstOrDefault();
            if (row == null)
            {
                snapshot.Os = OsInfo.Unknown();
                return;
            }
            snapshot.Os.Edition = Wrap(AsString(row, "Caption"), "WMI: Win32_OperatingSystem.Caption");
            snapshot.Os.Version = Wrap(AsString(row, "Version"), "WMI: Win32_OperatingSystem.Version");
            snapshot.Os.Build = Wrap(AsString(row, "BuildNumber"), "WMI: Win32_OperatingSystem.BuildNumber");
            snapshot.Os.Architecture = Wrap(AsString(row, "OSArchitecture"), "WMI: Win32_OperatingSystem.OSArchitecture");
        }

        // ---------- Storage ----------

        private void DetectDrives(HardwareSnapshot snapshot)
        {
            snapshot.Drives.Clear();
            var rows = SafeQuery("SELECT DeviceID, VolumeName, Size, FreeSpace FROM Win32_LogicalDisk WHERE DriveType = 3", snapshot);
            foreach (var row in rows)
            {
                var letter = AsString(row, "DeviceID");
                if (string.IsNullOrWhiteSpace(letter))
                {
                    continue;
                }
                snapshot.Drives.Add(new DriveEntry
                {
                    Letter = letter,
                    Label = AsString(row, "VolumeName"),
                    TotalBytes = AsNullableLong(row, "Size"),
                    FreeBytes = AsNullableLong(row, "FreeSpace")
                });
            }
        }

        // ---------- helpers ----------

        private List<ManagementBaseObject> SafeQuery(string wql, HardwareSnapshot snapshot)
        {
            var results = new List<ManagementBaseObject>();
            try
            {
                using (var searcher = new ManagementObjectSearcher(wql))
                {
                    foreach (var o in searcher.Get())
                    {
                        results.Add(o);
                    }
                }
            }
            catch (Exception ex)
            {
                snapshot.Errors.Add(wql + " -> " + ex.Message);
                _logger?.Warn("hw", "WMI query failed: " + wql, ex);
            }
            return results;
        }

        private static string AsString(ManagementBaseObject o, string property)
        {
            try
            {
                var raw = o[property];
                if (raw == null)
                {
                    return null;
                }
                var s = raw.ToString();
                return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
            }
            catch
            {
                return null;
            }
        }

        private static int? AsNullableInt(ManagementBaseObject o, string property)
        {
            try
            {
                var raw = o[property];
                if (raw == null)
                {
                    return null;
                }
                return Convert.ToInt32(raw);
            }
            catch
            {
                return null;
            }
        }

        private static long? AsNullableLong(ManagementBaseObject o, string property)
        {
            try
            {
                var raw = o[property];
                if (raw == null)
                {
                    return null;
                }
                return Convert.ToInt64(raw);
            }
            catch
            {
                return null;
            }
        }

        private static DetectedValue<string> Wrap(string value, string source)
        {
            return value != null
                ? new DetectedValue<string>(value, source)
                : DetectedValue<string>.Unknown(source);
        }

        private static string CollapseWhitespace(string text)
        {
            if (text == null)
            {
                return null;
            }
            return string.Join(" ", text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
