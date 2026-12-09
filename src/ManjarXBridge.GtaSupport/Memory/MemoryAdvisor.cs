using System;
using System.Collections.Generic;
using System.Linq;
using ManjarXBridge.Core.Helpers;

namespace ManjarXBridge.GtaSupport.Memory
{
    /// <summary>Facts about one page file on the system.</summary>
    public sealed class PageFileInfo
    {
        /// <summary>e.g. "C:\pagefile.sys".</summary>
        public string Path { get; set; }
        /// <summary>Current allocated size in MB (from Win32_PageFileUsage).</summary>
        public long CurrentSizeMb { get; set; }
        /// <summary>Peak usage in MB (from Win32_PageFileUsage).</summary>
        public long PeakUsageMb { get; set; }
        /// <summary>True when Windows manages the size automatically (Win32_ComputerSystem.AutomaticManagedPagefile).</summary>
        public bool SystemManaged { get; set; }
    }

    /// <summary>Inputs for the memory advisor, gathered from real sources.</summary>
    public sealed class MemoryFacts
    {
        public Core.Helpers.NativeMemoryStatus.MemoryStatus KernelStatus { get; set; }
        public List<PageFileInfo> PageFiles { get; set; } = new List<PageFileInfo>();
        /// <summary>Free bytes on the system drive (null when unknown).</summary>
        public long? SystemDriveFreeBytes { get; set; }
        /// <summary>Game process private bytes when running (null when not running).</summary>
        public long? GameProcessBytes { get; set; }
    }

    /// <summary>One advisor finding. Severity drives the UI tone.</summary>
    public sealed class MemoryFinding
    {
        public const string LevelInfo = "info";
        public const string LevelWarning = "warning";
        public const string LevelDanger = "danger";

        public string Level { get; set; }
        public string Title { get; set; }
        public string Detail { get; set; }
    }

    /// <summary>
    /// Low-memory advisor for the documented 16 GB experimental configuration.
    /// Facts (upstream README/NOTES, bymsec/victory-rx580):
    /// - The game uses about 20-23 GB of RAM; upstream recommends 32 GB physical RAM.
    /// - RAM + page file should total at least 40 GB (16 GB RAM therefore needs a page file
    ///   of roughly 24 GB or more, on an SSD).
    /// The advisor ONLY reports and explains. It never changes page file settings, never
    /// terminates applications, and never silently proceeds past a danger state.
    /// </summary>
    public static class MemoryAdvisor
    {
        public const long RamRecommendationBytes = 32L * 1024 * 1024 * 1024;
        public const long CombinedRamPlusPageFileTargetBytes = 40L * 1024 * 1024 * 1024;
        /// <summary>Upstream note: the game alone consumes roughly 20-23 GB.</summary>
        public const long GameRamConsumptionLowBytes = 20L * 1024 * 1024 * 1024;
        public const long GameRamConsumptionHighBytes = 23L * 1024 * 1024 * 1024;

        public static IReadOnlyList<MemoryFinding> Evaluate(MemoryFacts facts)
        {
            var findings = new List<MemoryFinding>();
            var kernel = facts?.KernelStatus;
            var hasKernel = kernel != null && kernel.IsValid;

            if (!hasKernel)
            {
                findings.Add(new MemoryFinding
                {
                    Level = MemoryFinding.LevelWarning,
                    Title = "Memory status unavailable",
                    Detail = "The kernel memory status could not be read. Launch advisories stay inactive until a reading exists."
                });
                return findings;
            }

            var totalRam = kernel.TotalPhysBytes;
            var availableRam = kernel.AvailPhysBytes;
            var commitLimit = kernel.CommitLimitBytes;
            var commitCharge = kernel.CommitChargeBytes;
            var gb = 1024.0 * 1024 * 1024;

            // 1) Physical RAM recommendation.
            if (totalRam >= RamRecommendationBytes)
            {
                findings.Add(new MemoryFinding
                {
                    Level = MemoryFinding.LevelInfo,
                    Title = "RAM matches the upstream recommendation",
                    Detail = Math.Round(totalRam / gb, 1) + " GB physical RAM detected. Upstream recommends 32 GB; the game uses about 20-23 GB."
                });
            }
            else if (totalRam >= 16L * 1024 * 1024 * 1024)
            {
                findings.Add(new MemoryFinding
                {
                    Level = MemoryFinding.LevelWarning,
                    Title = "16 GB RAM: experimental configuration",
                    Detail = "Upstream states 16 GB is not enough on its own (the game uses about 20-23 GB). A large SSD page file can make it work, but expect paging and stutters. Marked experimental."
                });
            }
            else
            {
                findings.Add(new MemoryFinding
                {
                    Level = MemoryFinding.LevelDanger,
                    Title = "RAM below the documented 16 GB minimum",
                    Detail = Math.Round(totalRam / gb, 1) + " GB physical RAM detected. Upstream requires at least 16 GB plus a large page file. Launching will very likely fail or thrash heavily."
                });
            }

            // 2) Combined RAM + page file target (upstream: at least 40 GB).
            if (commitLimit > 0)
            {
                if (commitLimit >= CombinedRamPlusPageFileTargetBytes)
                {
                    findings.Add(new MemoryFinding
                    {
                        Level = MemoryFinding.LevelInfo,
                        Title = "Commit limit meets the 40 GB target",
                        Detail = "RAM + page file (commit limit) is " + Math.Round(commitLimit / gb, 1) + " GB. Upstream recommends at least 40 GB combined for this game."
                    });
                }
                else
                {
                    var missing = Math.Round((CombinedRamPlusPageFileTargetBytes - commitLimit) / gb, 1);
                    findings.Add(new MemoryFinding
                    {
                        Level = MemoryFinding.LevelWarning,
                        Title = "Commit limit below the 40 GB target",
                        Detail = "RAM + page file (commit limit) is " + Math.Round(commitLimit / gb, 1) +
                                 " GB - about " + missing + " GB short. Upstream recommends a page file of roughly 24 GB or more on an SSD for 16-24 GB RAM systems. See the Page File Advisor below."
                    });
                }
            }

            // 3) Available RAM right now.
            if (availableRam < 8L * 1024 * 1024 * 1024)
            {
                findings.Add(new MemoryFinding
                {
                    Level = MemoryFinding.LevelWarning,
                    Title = "Low available physical memory",
                    Detail = "Only " + Math.Round(availableRam / gb, 1) + " GB of " + Math.Round(totalRam / gb, 1) +
                             " GB is currently free. Close memory-heavy applications yourself if you want more headroom - MANJAR never terminates programs."
                });
            }

            // 4) Page file presence and placement.
            var pageFiles = facts?.PageFiles ?? new List<PageFileInfo>();
            if (pageFiles.Count == 0)
            {
                findings.Add(new MemoryFinding
                {
                    Level = MemoryFinding.LevelDanger,
                    Title = "No page file detected",
                    Detail = "With 16 GB RAM and no page file the game cannot allocate its documented 20-23 GB footprint. Enable a page file (system-managed or a fixed SSD-based size) in Windows advanced system settings."
                });
            }
            else
            {
                var totalPageMb = pageFiles.Sum(p => p.CurrentSizeMb);
                findings.Add(new MemoryFinding
                {
                    Level = MemoryFinding.LevelInfo,
                    Title = "Page file detected",
                    Detail = string.Join("; ", pageFiles.Select(p =>
                        p.Path + " - " + p.CurrentSizeMb + " MB current, " + p.PeakUsageMb + " MB peak" + (p.SystemManaged ? " (system-managed)" : ""))) +
                        ". A system-managed or SSD-based page file is fine; the upstream guidance is RAM + page file >= 40 GB total."
                });
                if (totalPageMb < 24L * 1024)
                {
                    findings.Add(new MemoryFinding
                    {
                        Level = MemoryFinding.LevelWarning,
                        Title = "Page file smaller than the recommended size",
                        Detail = "All page files together are " + totalPageMb + " MB. For 16 GB RAM systems the upstream guidance works out to roughly 24 GB or more of page file on an SSD. Consider raising it manually in Windows settings - MANJAR will not change it for you."
                    });
                }
            }

            // 5) System drive space for the shader cache.
            if (facts.SystemDriveFreeBytes.HasValue && facts.SystemDriveFreeBytes.Value < 15L * 1024 * 1024 * 1024)
            {
                findings.Add(new MemoryFinding
                {
                    Level = MemoryFinding.LevelWarning,
                    Title = "System drive space is low",
                    Detail = Math.Round(facts.SystemDriveFreeBytes.Value / gb, 1) + " GB free on the system drive. The runtime builds a multi-GB shader/data cache under %LOCALAPPDATA%; keep at least 15-20 GB free."
                });
            }

            // 6) Commit charge headroom right now.
            if (commitLimit > 0 && commitCharge > 0)
            {
                var headroom = commitLimit - commitCharge;
                if (headroom < GameRamConsumptionLowBytes)
                {
                    findings.Add(new MemoryFinding
                    {
                        Level = MemoryFinding.LevelDanger,
                        Title = "Not enough commit headroom for the documented footprint",
                        Detail = "The game needs roughly 20-23 GB of commit, but only " + Math.Round(headroom / gb, 1) +
                                 " GB of commit is still available. Free memory or enlarge the page file before launching."
                    });
                }
                else
                {
                    findings.Add(new MemoryFinding
                    {
                        Level = MemoryFinding.LevelInfo,
                        Title = "Commit headroom",
                        Detail = Math.Round(headroom / gb, 1) + " GB of commit is currently available (game needs about 20-23 GB at peak)."
                    });
                }
            }

            return findings;
        }

        /// <summary>True when any finding has danger severity - the UI must warn before launching.</summary>
        public static bool HasDanger(IReadOnlyList<MemoryFinding> findings)
        {
            return findings != null && findings.Any(f => f.Level == MemoryFinding.LevelDanger);
        }

        /// <summary>Static advisor text (Page File Advisor card). Informational only.</summary>
        public static IReadOnlyList<string> GetPageFileAdvisorNotes()
        {
            return new List<string>
            {
                "System-managed page file: Windows sizes it automatically. Fine for most setups; on 16 GB systems it may not grow fast enough for the game's 20-23 GB footprint.",
                "SSD-based page file: place the page file on your fastest SSD. The upstream README requires the page file to be on an SSD and RAM + page file to total at least 40 GB.",
                "For 16-24 GB RAM systems that works out to roughly 24 GB or more of page file (for example: 16 GB RAM + 24 GB page file = 40 GB).",
                "How to change it yourself: Windows Settings > System > About > Advanced system settings > Performance > Advanced > Virtual memory. MANJAR XBRIDGE never modifies this for you.",
                "Never disable the page file to 'save the SSD' for this game - doing so makes the documented memory footprint impossible."
            };
        }
    }
}
