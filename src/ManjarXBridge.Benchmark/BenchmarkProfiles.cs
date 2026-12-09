using System;
using System.Collections.Generic;

namespace ManjarXBridge.Benchmark
{
    /// <summary>Benchmark scene profiles. Values mirror verified runtime output options.</summary>
    public sealed class BenchmarkProfileDefinition
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        /// <summary>Output resolution the profile is meant to measure (informational).</summary>
        public string OutputResolution { get; set; }
        /// <summary>Suggested MANJAR graphics profile id to pair with this scene.</summary>
        public string SuggestedGraphicsProfile { get; set; }
        public int WarmupSeconds { get; set; }
        public int DurationSeconds { get; set; }
    }

    public static class BenchmarkProfileCatalog
    {
        public static IReadOnlyList<BenchmarkProfileDefinition> All { get; } = new List<BenchmarkProfileDefinition>
        {
            new BenchmarkProfileDefinition
            {
                Id = "720p-performance",
                DisplayName = "720p Performance",
                OutputResolution = "1280x720",
                SuggestedGraphicsProfile = "rx580-performance",
                WarmupSeconds = 30,
                DurationSeconds = 120
            },
            new BenchmarkProfileDefinition
            {
                Id = "720p-balanced",
                DisplayName = "720p Balanced",
                OutputResolution = "1280x720",
                SuggestedGraphicsProfile = "rx580-balanced",
                WarmupSeconds = 30,
                DurationSeconds = 120
            },
            new BenchmarkProfileDefinition
            {
                Id = "1080p-performance",
                DisplayName = "1080p Performance",
                OutputResolution = "1920x1080",
                SuggestedGraphicsProfile = "rx580-performance",
                WarmupSeconds = 30,
                DurationSeconds = 120
            }
        };

        public static BenchmarkProfileDefinition Get(string id)
        {
            foreach (var p in All)
            {
                if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return p;
                }
            }
            return All[0];
        }
    }
}
