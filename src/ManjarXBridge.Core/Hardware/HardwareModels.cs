using System;
using System.Collections.Generic;
using ManjarXBridge.Core.Detection;

namespace ManjarXBridge.Core.Hardware
{
    public sealed class CpuInfo
    {
        public DetectedValue<string> Name { get; set; }
        public DetectedValue<int> PhysicalCores { get; set; }
        public DetectedValue<int> LogicalProcessors { get; set; }
        public DetectedValue<double> UtilizationPercent { get; set; }
        public DetectedValue<double> MaxClockMHz { get; set; }

        public static CpuInfo Unknown() => new CpuInfo
        {
            Name = DetectedValue<string>.Unknown("WMI: Win32_Processor"),
            PhysicalCores = DetectedValue<int>.Unknown("WMI: Win32_Processor"),
            LogicalProcessors = DetectedValue<int>.Unknown("WMI: Win32_Processor"),
            UtilizationPercent = DetectedValue<double>.Unknown("PerformanceCounter: Processor %"),
            MaxClockMHz = DetectedValue<double>.Unknown("WMI: Win32_Processor")
        };
    }

    public sealed class GpuInfo
    {
        /// <summary>Zero-based adapter position in the enumeration order.</summary>
        public int Index { get; set; }
        public DetectedValue<string> Name { get; set; }
        public DetectedValue<string> Manufacturer { get; set; }
        public DetectedValue<string> DriverVersion { get; set; }
        public DetectedValue<string> DriverDate { get; set; }
        public DetectedValue<long> VramBytes { get; set; }
        /// <summary>Optional human-readable explanation of how VRAM was measured.</summary>
        public string VramNote { get; set; }
        public DetectedValue<string> Status { get; set; }
        /// <summary>PCI plug-and-play device id, e.g. PCI\VEN_1002&amp;DEV_67DF&amp;SUBSYS_... Used for
        /// GPU architecture identification (Polaris detection).</summary>
        public DetectedValue<string> PnpDeviceId { get; set; }

        public static GpuInfo Unknown(int index) => new GpuInfo
        {
            Index = index,
            Name = DetectedValue<string>.Unknown("WMI: Win32_VideoController"),
            Manufacturer = DetectedValue<string>.Unknown("WMI: Win32_VideoController"),
            DriverVersion = DetectedValue<string>.Unknown("WMI: Win32_VideoController"),
            DriverDate = DetectedValue<string>.Unknown("WMI: Win32_VideoController"),
            VramBytes = DetectedValue<long>.Unknown("WMI / Registry fallback"),
            Status = DetectedValue<string>.Unknown("WMI: Win32_VideoController"),
            PnpDeviceId = DetectedValue<string>.Unknown("WMI: Win32_VideoController.PNPDeviceID")
        };
    }

    public sealed class MemoryInfo
    {
        public DetectedValue<long> TotalBytes { get; set; }
        public DetectedValue<long> AvailableBytes { get; set; }

        public long? UsedBytes
        {
            get
            {
                if (TotalBytes.HasValue && AvailableBytes.HasValue)
                {
                    return Math.Max(0, TotalBytes.Value - AvailableBytes.Value);
                }
                return null;
            }
        }

        public double? UsedPercent
        {
            get
            {
                if (TotalBytes.HasValue && AvailableBytes.HasValue && TotalBytes.Value > 0)
                {
                    return Math.Round((TotalBytes.Value - AvailableBytes.Value) * 100.0 / TotalBytes.Value, 1);
                }
                return null;
            }
        }

        public static MemoryInfo Unknown() => new MemoryInfo
        {
            TotalBytes = DetectedValue<long>.Unknown("WMI: Win32_ComputerSystem.TotalPhysicalMemory"),
            AvailableBytes = DetectedValue<long>.Unknown("WMI: Win32_OperatingSystem.FreePhysicalMemory")
        };
    }

    public sealed class OsInfo
    {
        public DetectedValue<string> Edition { get; set; }
        public DetectedValue<string> Version { get; set; }
        public DetectedValue<string> Build { get; set; }
        public DetectedValue<string> Architecture { get; set; }

        public static OsInfo Unknown() => new OsInfo
        {
            Edition = DetectedValue<string>.Unknown("WMI: Win32_OperatingSystem"),
            Version = DetectedValue<string>.Unknown("WMI: Win32_OperatingSystem"),
            Build = DetectedValue<string>.Unknown("WMI: Win32_OperatingSystem"),
            Architecture = DetectedValue<string>.Unknown("WMI: Win32_OperatingSystem")
        };
    }

    public sealed class DriveEntry
    {
        public string Letter { get; set; }
        public string Label { get; set; }
        public long? TotalBytes { get; set; }
        public long? FreeBytes { get; set; }
        public string Source { get; set; } = "WMI: Win32_LogicalDisk";

        public double? UsedPercent
        {
            get
            {
                if (TotalBytes.HasValue && FreeBytes.HasValue && TotalBytes.Value > 0)
                {
                    return Math.Round((TotalBytes.Value - FreeBytes.Value) * 100.0 / TotalBytes.Value, 1);
                }
                return null;
            }
        }
    }

    /// <summary>Snapshot of everything the detection engine could see at a point in time.</summary>
    public sealed class HardwareSnapshot
    {
        public DateTime CapturedUtc { get; set; } = DateTime.UtcNow;
        public double DetectionMs { get; set; }
        public string DetectionPipeline { get; set; } = "WMI + PerformanceCounters";
        public CpuInfo Cpu { get; set; } = CpuInfo.Unknown();
        public List<GpuInfo> Gpus { get; set; } = new List<GpuInfo>();
        public MemoryInfo Memory { get; set; } = MemoryInfo.Unknown();
        public OsInfo Os { get; set; } = OsInfo.Unknown();
        public List<DriveEntry> Drives { get; set; } = new List<DriveEntry>();
        public List<string> Errors { get; set; } = new List<string>();
    }
}
