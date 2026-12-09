using System;
using System.Collections.Generic;
using System.Linq;
using ManjarXBridge.GtaSupport.Gpu;
using ManjarXBridge.GtaSupport.GtaGame;
using ManjarXBridge.GtaSupport.Memory;
using ManjarXBridge.GtaSupport.Runtime;
using ManjarXBridge.Logging;

namespace ManjarXBridge.GtaSupport.Diagnostics
{
    /// <summary>Structured diagnostic report exported by the user. Contains no game assets.</summary>
    public sealed class DiagnosticsReport
    {
        public DateTime GeneratedUtc { get; set; } = DateTime.UtcNow;
        public string ManjarVersion { get; set; }
        public object Hardware { get; set; }
        public object Runtime { get; set; }
        public object Game { get; set; }
        public object Memory { get; set; }
        public object GraphicsProfile { get; set; }
        public object BenchmarkSummary { get; set; }
        public List<string> RecentErrors { get; set; } = new List<string>();
    }

    /// <summary>
    /// Builds a diagnostic report from real inputs only. The report is exported on explicit
    /// user action and contains hardware facts, versions and settings - never game files,
    /// personal folders or credentials (the logging layer redacts tokens separately).
    /// </summary>
    public sealed class DiagnosticsCollector
    {
        private readonly ILogger _logger;

        public DiagnosticsCollector(ILogger logger)
        {
            _logger = logger;
        }

        public DiagnosticsReport Build(
            string manjarVersion,
            object hardwareSnapshot,
            OldWolfRuntimeReport runtimeReport,
            GtaGameReport gameReport,
            MemoryFacts memoryFacts,
            object graphicsProfile,
            object benchmarkSummary,
            IEnumerable<string> recentErrors)
        {
            var findings = MemoryAdvisor.Evaluate(memoryFacts);
            return new DiagnosticsReport
            {
                ManjarVersion = manjarVersion,
                Hardware = hardwareSnapshot,
                Runtime = runtimeReport == null ? null : new
                {
                    runtimeReport.Status,
                    runtimeReport.DetectedVersion,
                    runtimeReport.LatestUpstreamVersion,
                    runtimeReport.LauncherExePath,
                    runtimeReport.DotNet8DesktopRuntimePresent,
                    runtimeReport.DotNet8Detail,
                    runtimeReport.SupportsFrameGeneration,
                    runtimeReport.SupportsFsr
                },
                Game = gameReport == null ? null : new
                {
                    gameReport.GameFolder,
                    gameReport.ExecutablePath,
                    gameReport.ExecutableFound,
                    gameReport.ExecutableSizeBytes,
                    gameReport.GameDriveFreeBytes,
                    gameReport.GameDriveMediaType
                },
                Memory = new
                {
                    KernelStatus = memoryFacts?.KernelStatus,
                    PageFiles = memoryFacts?.PageFiles,
                    Findings = findings.Select(f => new { f.Level, f.Title, f.Detail }).ToList()
                },
                GraphicsProfile = graphicsProfile,
                BenchmarkSummary = benchmarkSummary,
                RecentErrors = recentErrors != null ? recentErrors.Take(50).ToList() : new List<string>()
            };
        }
    }
}
