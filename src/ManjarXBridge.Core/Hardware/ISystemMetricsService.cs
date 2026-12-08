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
        public double? GpuPercent { get; set; }
        public long? VramUsedBytes { get; set; }
        public bool GpuCountersAvailable { get; set; }
        public bool VramCountersAvailable { get; set; }
    }

    public interface ISystemMetricsService
    {
        /// <summary>Reads one live sample. Returns a sample with null fields when a counter is unavailable.</summary>
        Task<MetricSample> ReadAsync();

        /// <summary>Total physical RAM used to compute RAM percentages; supplied by the last hardware snapshot.</summary>
        void SetTotalRamBytes(long? totalBytes);
    }
}
