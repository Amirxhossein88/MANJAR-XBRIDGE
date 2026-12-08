using System;
using System.Collections.Generic;

namespace ManjarXBridge.Core.Performance
{
    public enum PerformanceProfileKind
    {
        LowEnd = 0,
        Balanced = 1,
        HighPerformance = 2,
        Custom = 3
    }

    /// <summary>
    /// Static definition of a performance profile. In v0.1 profiles are definitions and saved
    /// configuration only - they never change system state.
    /// </summary>
    public sealed class PerformanceProfileDefinition
    {
        public PerformanceProfileKind Kind { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        /// <summary>Always false in v0.1. When true in a future version it means the profile applies real changes.</summary>
        public bool AppliesSystemChanges { get; set; }

        public string StatusNote => AppliesSystemChanges
            ? "This profile applies system changes when enabled."
            : "v0.1: definition and saved configuration only. No system changes are applied.";
    }

    public static class PerformanceProfileCatalog
    {
        public static IReadOnlyList<PerformanceProfileDefinition> All { get; } = new List<PerformanceProfileDefinition>
        {
            new PerformanceProfileDefinition
            {
                Kind = PerformanceProfileKind.LowEnd,
                DisplayName = "Low-End",
                Description = "Intended for very modest hardware. Future versions will favour lightweight rendering paths, conservative upscale targets and reduced background work."
            },
            new PerformanceProfileDefinition
            {
                Kind = PerformanceProfileKind.Balanced,
                DisplayName = "Balanced",
                Description = "A middle ground between image quality and frame rate. Future versions will map this to a moderate upscaling and frame-generation configuration."
            },
            new PerformanceProfileDefinition
            {
                Kind = PerformanceProfileKind.HighPerformance,
                DisplayName = "Performance",
                Description = "Prioritises frame rate over visual fidelity. Future versions will map this to aggressive upscaling targets and low-latency settings."
            },
            new PerformanceProfileDefinition
            {
                Kind = PerformanceProfileKind.Custom,
                DisplayName = "Custom",
                Description = "A hand-tuned configuration stored locally. Fine-grained controls arrive together with the compatibility engines."
            }
        };

        public static PerformanceProfileDefinition Get(PerformanceProfileKind kind)
        {
            foreach (var p in All)
            {
                if (p.Kind == kind)
                {
                    return p;
                }
            }
            return All[1];
        }
    }

    /// <summary>User-selected profile, persisted as plain configuration.</summary>
    public sealed class PerformanceSettings
    {
        public PerformanceProfileKind SelectedProfile { get; set; } = PerformanceProfileKind.Balanced;
    }
}
