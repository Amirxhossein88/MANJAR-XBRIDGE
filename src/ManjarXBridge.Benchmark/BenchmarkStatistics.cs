using System;
using System.Collections.Generic;
using System.Linq;

namespace ManjarXBridge.Benchmark
{
    /// <summary>
    /// Frame-time statistics. All inputs are measured milliseconds; nothing is estimated.
    /// The benchmark ALWAYS keeps real rendered FPS and displayed FPS separate:
    /// - RealFps is computed from application-rendered frames only.
    /// - DisplayFps is computed from displayed frames (after frame generation) when the
    ///   capture exposes them, otherwise it stays null.
    /// </summary>
    public static class BenchmarkStatistics
    {
        public sealed class FrameStats
        {
            public int FrameCount { get; set; }
            /// <summary>Frames per second from the mean frame time.</summary>
            public double? AverageFps { get; set; }
            /// <summary>Average frame time in ms.</summary>
            public double? AverageFrameTimeMs { get; set; }
            /// <summary>1% low FPS: mean of the worst 1% frame times, converted to FPS.</summary>
            public double? OnePercentLowFps { get; set; }
            /// <summary>99th percentile frame time in ms.</summary>
            public double? P99FrameTimeMs { get; set; }
        }

        /// <summary>Computes statistics from a frame-time list in milliseconds.</summary>
        public static FrameStats Compute(IReadOnlyList<double> frameTimesMs)
        {
            var stats = new FrameStats();
            if (frameTimesMs == null || frameTimesMs.Count == 0)
            {
                return stats;
            }
            var times = frameTimesMs.Where(t => t > 0 && !double.IsNaN(t) && !double.IsInfinity(t))
                .OrderBy(t => t)
                .ToList();
            if (times.Count == 0)
            {
                return stats;
            }

            stats.FrameCount = times.Count;
            var mean = times.Average();
            stats.AverageFrameTimeMs = Math.Round(mean, 3);
            stats.AverageFps = Math.Round(1000.0 / mean, 2);

            // 1% low: average of the worst (longest) 1% of frame times -> FPS.
            int worstCount = Math.Max(1, (int)Math.Round(times.Count * 0.01));
            var worst = times.Skip(times.Count - worstCount).Take(worstCount).ToList();
            var worstMean = worst.Average();
            stats.OnePercentLowFps = Math.Round(1000.0 / worstMean, 2);

            // 99th percentile frame time (longer tail): ceil-based index.
            int p99Index = (int)Math.Ceiling(times.Count * 0.99) - 1;
            if (p99Index < 0)
            {
                p99Index = 0;
            }
            if (p99Index >= times.Count)
            {
                p99Index = times.Count - 1;
            }
            stats.P99FrameTimeMs = Math.Round(times[p99Index], 3);
            return stats;
        }

        /// <summary>
        /// Splits a PresentMon parse result into the real-render and displayed views.
        /// - Real frames: rows that were NOT produced by a frame-generation SDK (when
        ///   FrameType is known). When FrameType is absent, every row is treated as a
        ///   rendered frame (classic PresentMon captures).
        /// - Display frames: rows flagged as displayed; when the capture has no display
        ///   information, displayed FPS stays null (never faked).
        /// </summary>
        public static (FrameStats real, FrameStats displayed) SplitRealAndDisplayed(
            PresentMon.PresentMonParseResult parse)
        {
            var realTimes = new List<double>();
            var displayTimes = new List<double>();
            bool anyDisplayInfo = false;

            foreach (var frame in parse.Frames)
            {
                if (!frame.IsGeneratedFrame)
                {
                    var t = frame.MsBetweenAppPresent ?? frame.MsBetweenPresents;
                    if (t.HasValue)
                    {
                        realTimes.Add(t.Value);
                    }
                }
                if (frame.WasDisplayed.HasValue)
                {
                    anyDisplayInfo = true;
                    if (frame.WasDisplayed.Value)
                    {
                        var t = frame.MsBetweenDisplayChange ?? frame.MsBetweenPresents;
                        if (t.HasValue)
                        {
                            displayTimes.Add(t.Value);
                        }
                    }
                }
            }

            if (!anyDisplayInfo)
            {
                // Classic captures (no FrameType / displayed flag): the presence of
                // display-change times means the frames reached the screen. There is no
                // frame-generation marker to filter, so use those times directly.
                if (parse.Frames.Any(f => f.MsBetweenDisplayChange.HasValue))
                {
                    anyDisplayInfo = true;
                    foreach (var frame in parse.Frames)
                    {
                        if (frame.MsBetweenDisplayChange.HasValue)
                        {
                            displayTimes.Add(frame.MsBetweenDisplayChange.Value);
                        }
                    }
                }
            }

            var real = Compute(realTimes);
            var displayed = anyDisplayInfo ? Compute(displayTimes) : new FrameStats();
            return (real, displayed);
        }
    }
}
