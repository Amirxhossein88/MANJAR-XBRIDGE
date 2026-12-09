using System;
using System.Collections.Generic;

namespace ManjarXBridge.GtaSupport.Memory
{
    /// <summary>Memory health warning level for the visual indicator.</summary>
    public enum MemoryHealthLevel
    {
        /// <summary>Enough physical headroom for the documented 20-23 GB runtime load path.</summary>
        Healthy,
        /// <summary>Tight but usable - warnings should be visible before launch.</summary>
        Caution,
        /// <summary>Danger: expect paging, stutter or failure; user must acknowledge.</summary>
        Critical
    }

    /// <summary>Visual memory health verdict with honest reasons.</summary>
    public sealed class MemoryHealthVerdict
    {
        public MemoryHealthLevel Level { get; set; }
        public string Title { get; set; }
        public List<string> Reasons { get; } = new List<string>();

        public string Summary
        {
            get
            {
                if (Reasons.Count == 0) return Title;
                return Title + " - " + string.Join(" ", Reasons.ToArray());
            }
        }
    }

    /// <summary>
    /// Maps kernel memory facts to a Healthy / Caution / Critical indicator for the
    /// console UI. Pure logic, fully unit-testable. The upstream runtime documents
    /// around 20-23 GB of RAM use and recommends 32 GB physical RAM - the thresholds
    /// below encode that guidance without ever inventing numbers.
    /// </summary>
    public static class MemoryHealthIndicator
    {
        /// <summary>Physical RAM at or below which MANJAR stays in experimental mode (upstream: 16 GB is not enough).</summary>
        public const long ExperimentalRamThresholdBytes = 20L * 1024 * 1024 * 1024; // < 20 GB physical

        /// <summary>Below this free-physical value the session is Critical.</summary>
        public const long CriticalFreeBytes = 3L * 1024 * 1024 * 1024; // < 3 GB free

        /// <summary>Below this free-physical value the session is Caution.</summary>
        public const long CautionFreeBytes = 8L * 1024 * 1024 * 1024; // < 8 GB free

        public static MemoryHealthVerdict Evaluate(MemoryFacts facts)
        {
            var verdict = new MemoryHealthVerdict { Level = MemoryHealthLevel.Healthy, Title = "Memory healthy" };

            if (facts == null || facts.KernelStatus == null || !facts.KernelStatus.IsValid)
            {
                verdict.Level = MemoryHealthLevel.Caution;
                verdict.Title = "Memory unknown";
                verdict.Reasons.Add("Kernel memory status could not be read; values will be shown as Unknown.");
                return verdict;
            }

            var total = facts.KernelStatus.TotalPhysBytes;
            var free = facts.KernelStatus.AvailPhysBytes;

            if (total <= 0)
            {
                verdict.Level = MemoryHealthLevel.Caution;
                verdict.Title = "Memory unknown";
                verdict.Reasons.Add("Physical RAM size reported as zero by the kernel.");
                return verdict;
            }

            // Physical RAM under the documented runtime needs => experimental mode.
            if (total < ExperimentalRamThresholdBytes)
            {
                verdict.Level = MemoryHealthLevel.Caution;
                verdict.Title = "Experimental memory configuration";
                verdict.Reasons.Add("Upstream documents 20-23 GB game RAM use and recommends 32 GB physical RAM; this system has "
                    + (total / (1024.0 * 1024.0 * 1024.0)).ToString("0") + " GB.");
            }

            if (free < CriticalFreeBytes)
            {
                verdict.Level = MemoryHealthLevel.Critical;
                verdict.Title = "Memory critical";
                verdict.Reasons.Add("Only " + (free / (1024.0 * 1024.0 * 1024.0)).ToString("0.0")
                    + " GB physical memory free; paging and stutter are likely.");
            }
            else if (free < CautionFreeBytes && verdict.Level == MemoryHealthLevel.Healthy)
            {
                verdict.Level = MemoryHealthLevel.Caution;
                verdict.Title = "Memory caution";
                verdict.Reasons.Add((free / (1024.0 * 1024.0 * 1024.0)).ToString("0.0")
                    + " GB physical memory free - watch the runtime watchdog warnings.");
            }

            // No page file at all with small RAM is dangerous (advisory only; MANJAR never changes settings).
            if (facts.PageFiles != null && facts.PageFiles.Count == 0 && total < ExperimentalRamThresholdBytes
                && verdict.Level == MemoryHealthLevel.Healthy)
            {
                verdict.Level = MemoryHealthLevel.Caution;
                verdict.Title = "Memory caution";
                verdict.Reasons.Add("No page file detected. A page file cannot replace physical RAM but its absence increases the risk of hard failures.");
            }

            if (verdict.Reasons.Count == 0)
            {
                verdict.Reasons.Add((free / (1024.0 * 1024.0 * 1024.0)).ToString("0.0") + " GB of "
                    + (total / (1024.0 * 1024.0 * 1024.0)).ToString("0") + " GB physical memory free.");
            }

            return verdict;
        }
    }
}
