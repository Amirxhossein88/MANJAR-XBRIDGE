using System;
using System.Threading.Tasks;

namespace ManjarXBridge.Core.Hardware
{
    /// <summary>Lightweight live telemetry sample used by the Performance page and Dashboard.</summary>
    public sealed class MetricSample
    {
        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
        public double? CpuPercent { get; set; }
        public double? RamUsedPercent { get; set; }
        public long? RamUsedBytes { get; set; }
        public long? RamTotalBytes { get; set; }
        /// <summary>Available physical memory (kernel GlobalMemoryStatusEx or WMI). Never invented.</summary>
        public long? RamAvailableBytes { get; set; }
        /// <summary>Current commit charge in bytes (RAM + page file usage), when measurable.</summary>
        public long? CommitBytes { get; set; }
        /// <summary>Commit limit in bytes (physical RAM + all page files), when measurable.</summary>
        public long? CommitLimitBytes { get; set; }
        public double? GpuPercent { get; set; }
        public long? VramUsedBytes { get; set; }
        public bool GpuCountersAvailable { get; set; }
        public bool VramCountersAvailable { get; set; }
        /// <summary>CPU percent of the monitored game process, when identified.</summary>
        public double? GameProcessCpuPercent { get; set; }
        /// <summary>Private bytes of the monitored game process, when identified.</summary>
        public long? GameProcessRamBytes { get; set; }
        /// <summary>Real rendered FPS measured with an external frame-time capture. Null = not measured.</summary>
        public double? RealFps { get; set; }
        /// <summary>Displayed FPS (after frame generation) when a capture source provides it. Null = not measured.</summary>
        public double? DisplayFps { get; set; }
    }

    public interface ISystemMetricsService
    {
        /// <summary>Reads one live sample. Returns a sample with null fields when a counter is unavailable.</summary>
        Task<MetricSample> ReadAsync();

        /// <summary>Total physical RAM used to compute RAM percentages; supplied by the last hardware snapshot.</summary>
        void SetTotalRamBytes(long? totalBytes);

        /// <summary>Sets the process name monitored for per-game CPU/RAM (e.g. the GTA VI executable).</summary>
        void SetGameProcessName(string processName);

        /// <summary>Publishes externally measured frame rates (PresentMon capture); values expire after a few seconds.</summary>
        void SetMeasuredFrameRate(double? realFps, double? displayFps);
    }
}
