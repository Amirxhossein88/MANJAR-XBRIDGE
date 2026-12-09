using System;
using System.Collections.Generic;
using ManjarXBridge.Benchmark.PresentMon;

namespace ManjarXBridge.Benchmark
{
    /// <summary>Snapshot captured during a benchmark session (one per sampler tick).</summary>
    public sealed class BenchmarkSample
    {
        public DateTime TimestampUtc { get; set; }
        public double? CpuPercent { get; set; }
        public double? GpuPercent { get; set; }
        public long? VramUsedBytes { get; set; }
        public long? RamUsedBytes { get; set; }
        public long? RamAvailableBytes { get; set; }
        public long? CommitBytes { get; set; }
        public long? CommitLimitBytes { get; set; }
        public double? GameProcessCpuPercent { get; set; }
        public long? GameProcessRamBytes { get; set; }
    }

    /// <summary>Event that happened during the run (crash, driver reset, warnings).</summary>
    public sealed class BenchmarkEvent
    {
        public DateTime TimestampUtc { get; set; }
        public string Kind { get; set; }   // "game-exit", "runtime-exit", "driver-reset", "note"
        public string Detail { get; set; }
    }

    /// <summary>Complete, honest benchmark result.</summary>
    public sealed class BenchmarkResult
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public DateTime StartedUtc { get; set; }
        public DateTime FinishedUtc { get; set; }
        public string ProfileId { get; set; }
        public string ProfileDisplayName { get; set; }
        public string GameExecutable { get; set; }
        public int WarmupSeconds { get; set; }
        public int MeasuredDurationSeconds { get; set; }

        // Real rendered frames (application presents).
        public BenchmarkStatistics.FrameStats RealFrames { get; set; }
        // Displayed frames (after frame generation) - null fields when not measurable.
        public BenchmarkStatistics.FrameStats DisplayFrames { get; set; }
        /// <summary>True when a PresentMon capture actually supplied frame data.</summary>
        public bool FrameCaptureAvailable { get; set; }
        public string FrameCaptureDetail { get; set; }

        public double? AverageCpuPercent { get; set; }
        public double? AverageGpuPercent { get; set; }
        public long? PeakVramBytes { get; set; }
        public double? AverageRamUsedBytes { get; set; }
        public double? PeakCommitBytes { get; set; }
        public double? PeakGameProcessBytes { get; set; }

        public List<BenchmarkSample> Samples { get; set; } = new List<BenchmarkSample>();
        public List<BenchmarkEvent> Events { get; set; } = new List<BenchmarkEvent>();
        public List<BenchmarkSample> WarmupSamples { get; set; } = new List<BenchmarkSample>();
        public int WarmupSamplesSkipped { get; set; }
        public string GraphicsProfileSnapshot { get; set; }
        public string RuntimeVersionSnapshot { get; set; }
        public string MachineNote { get; set; }
    }

    /// <summary>Writes benchmark reports as JSON and readable HTML.</summary>
    public static class BenchmarkReportWriter
    {
        public static string ToJson(BenchmarkResult result)
        {
            return Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented);
        }

        public static string ToHtml(BenchmarkResult result)
        {
            var real = result.RealFrames;
            var display = result.DisplayFrames;
            string fmt(double? v, string unit = "") => v.HasValue ? Math.Round(v.Value, 2) + unit : "Not available";
            var sb = new System.Text.StringBuilder();
            sb.Append("<!DOCTYPE html><html><head><meta charset='utf-8'><title>MANJAR XBRIDGE Benchmark Report</title>");
            sb.Append("<style>body{background:#121216;color:#e4e4f0;font-family:Segoe UI,Arial,sans-serif;margin:32px}");
            sb.Append(".card{background:#1b1b22;border:1px solid #2c2c38;border-radius:12px;padding:18px;margin:14px 0}");
            sb.Append("h1{color:#a855f7;font-size:22px}h2{color:#c9b3ff;font-size:16px}table{border-collapse:collapse;width:100%}");
            sb.Append("td,th{border:1px solid #2c2c38;padding:6px 10px;text-align:left}th{background:#23232e;color:#a855f7}");
            sb.Append(".dim{color:#8c8ca6;font-size:12px}.ok{color:#4ade80}.warn{color:#facc15}</style></head><body>");
            sb.Append("<h1>MANJAR XBRIDGE - GTA VI Benchmark Report</h1>");
            sb.Append("<div class='dim'>Generated " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss") + " UTC | MANJAR reports measured data only.</div>");
            sb.Append("<div class='card'><h2>Run</h2><table>");
            sb.Append("<tr><th>Profile</th><td>" + Escape(result.ProfileDisplayName) + " (" + Escape(result.ProfileId) + ")</td></tr>");
            sb.Append("<tr><th>Started (UTC)</th><td>" + result.StartedUtc.ToString("yyyy-MM-dd HH:mm:ss") + "</td></tr>");
            sb.Append("<tr><th>Measured duration</th><td>" + result.MeasuredDurationSeconds + " s (warm-up skipped: " + result.WarmupSeconds + " s)</td></tr>");
            sb.Append("<tr><th>Game executable</th><td>" + Escape(result.GameExecutable) + "</td></tr>");
            sb.Append("<tr><th>Runtime version</th><td>" + Escape(result.RuntimeVersionSnapshot ?? "Unknown") + "</td></tr>");
            sb.Append("<tr><th>Graphics profile</th><td>" + Escape(result.GraphicsProfileSnapshot ?? "-") + "</td></tr>");
            sb.Append("</table></div>");

            sb.Append("<div class='card'><h2>REAL rendered FPS (application frames)</h2><table>");
            sb.Append("<tr><th>Average</th><th>1% low</th><th>Avg frame time</th><th>99th pct frame time</th><th>Frames counted</th></tr>");
            sb.Append("<tr><td><b>" + fmt(real?.AverageFps) + "</b></td><td>" + fmt(real?.OnePercentLowFps) +
                      "</td><td>" + fmt(real?.AverageFrameTimeMs, " ms") + "</td><td>" + fmt(real?.P99FrameTimeMs, " ms") +
                      "</td><td>" + (real?.FrameCount ?? 0) + "</td></tr></table>");
            sb.Append("<div class='" + (result.FrameCaptureAvailable ? "ok" : "warn") + "'>" + Escape(result.FrameCaptureDetail ?? "") + "</div></div>");

            sb.Append("<div class='card'><h2>DISPLAY FPS (after frame generation)</h2><table>");
            sb.Append("<tr><th>Average</th><th>1% low</th><th>Frames counted</th></tr>");
            sb.Append("<tr><td><b>" + fmt(display?.AverageFps) + "</b></td><td>" + fmt(display?.OnePercentLowFps) +
                      "</td><td>" + (display?.FrameCount ?? 0) + "</td></tr></table>");
            sb.Append("<div class='dim'>Displayed FPS is only reported when the capture exposed displayed frames (e.g. frame generation active). It is never merged with real FPS.</div></div>");

            sb.Append("<div class='card'><h2>System averages during measurement</h2><table>");
            sb.Append("<tr><th>CPU</th><th>GPU util</th><th>Peak VRAM</th><th>Avg RAM used</th><th>Peak commit</th><th>Peak game process memory</th></tr>");
            sb.Append("<tr><td>" + fmt(result.AverageCpuPercent, " %") + "</td><td>" + fmt(result.AverageGpuPercent, " %") +
                      "</td><td>" + FmtBytes(result.PeakVramBytes) + "</td><td>" + FmtBytes(result.AverageRamUsedBytes) +
                      "</td><td>" + FmtBytes(result.PeakCommitBytes) + "</td><td>" + FmtBytes(result.PeakGameProcessBytes) + "</td></tr></table></div>");

            if (result.Events.Count > 0)
            {
                sb.Append("<div class='card'><h2>Events</h2><table><tr><th>Time (UTC)</th><th>Kind</th><th>Detail</th></tr>");
                foreach (var e in result.Events)
                {
                    sb.Append("<tr><td>" + e.TimestampUtc.ToString("HH:mm:ss") + "</td><td>" + Escape(e.Kind) + "</td><td>" + Escape(e.Detail) + "</td></tr>");
                }
                sb.Append("</table></div>");
            }

            sb.Append("<div class='card'><h2>Samples (" + result.Samples.Count + ")</h2><table><tr><th>Time</th><th>CPU %</th><th>GPU %</th><th>VRAM</th><th>RAM used</th><th>Commit</th><th>Game RAM</th></tr>");
            foreach (var s in result.Samples)
            {
                sb.Append("<tr><td>" + s.TimestampUtc.ToString("HH:mm:ss") + "</td><td>" + N(s.CpuPercent) + "</td><td>" + N(s.GpuPercent) +
                          "</td><td>" + FmtBytes(s.VramUsedBytes) + "</td><td>" + FmtBytes(s.RamUsedBytes) + "</td><td>" + FmtBytes(s.CommitBytes) +
                          "</td><td>" + FmtBytes(s.GameProcessRamBytes) + "</td></tr>");
            }
            sb.Append("</table></div>");
            sb.Append("</body></html>");
            return sb.ToString();
        }

        private static string N(double? v) => v.HasValue ? Math.Round(v.Value, 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : "NA";

        private static string FmtBytes(double? bytes)
        {
            if (!bytes.HasValue)
            {
                return "NA";
            }
            double gb = bytes.Value / (1024.0 * 1024 * 1024);
            return gb >= 1 ? Math.Round(gb, 2) + " GB" : Math.Round(bytes.Value / (1024.0 * 1024), 0) + " MB";
        }

        private static string Escape(string text)
        {
            if (text == null)
            {
                return "";
            }
            return text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }

    /// <summary>Persists benchmark results under the MANJAR data root.</summary>
    public sealed class BenchmarkStore
    {
        private readonly Func<string> _directoryProvider;

        public BenchmarkStore(Func<string> directoryProvider)
        {
            _directoryProvider = directoryProvider;
        }

        public string Save(BenchmarkResult result, out string htmlPath)
        {
            var dir = _directoryProvider();
            System.IO.Directory.CreateDirectory(dir);
            var stamp = result.FinishedUtc.ToString("yyyyMMdd-HHmmss");
            var jsonPath = System.IO.Path.Combine(dir, "benchmark-" + stamp + "-" + result.Id + ".json");
            htmlPath = System.IO.Path.Combine(dir, "benchmark-" + stamp + "-" + result.Id + ".html");
            System.IO.File.WriteAllText(jsonPath, BenchmarkReportWriter.ToJson(result));
            System.IO.File.WriteAllText(htmlPath, BenchmarkReportWriter.ToHtml(result));
            return jsonPath;
        }

        public IReadOnlyList<BenchmarkResult> LoadAll()
        {
            var list = new List<BenchmarkResult>();
            var dir = _directoryProvider();
            if (!System.IO.Directory.Exists(dir))
            {
                return list;
            }
            foreach (var file in System.IO.Directory.GetFiles(dir, "benchmark-*.json"))
            {
                try
                {
                    var result = Newtonsoft.Json.JsonConvert.DeserializeObject<BenchmarkResult>(
                        System.IO.File.ReadAllText(file));
                    if (result != null)
                    {
                        list.Add(result);
                    }
                }
                catch (Exception)
                {
                    // Corrupt report files are skipped, not shown as fake data.
                }
            }
            return list;
        }
    }
}
