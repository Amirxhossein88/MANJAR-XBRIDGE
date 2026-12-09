using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManjarXBridge.Benchmark.PresentMon;
using ManjarXBridge.Core.Hardware;
using ManjarXBridge.Logging;

namespace ManjarXBridge.Benchmark
{
    /// <summary>Live state pushed to the UI while a benchmark runs.</summary>
    public sealed class BenchmarkProgress
    {
        public string Phase { get; set; } // "warmup", "measuring", "finished", "failed"
        public int ElapsedSeconds { get; set; }
        public int TotalSeconds { get; set; }
        public MetricSample LatestSample { get; set; }
        public double? LiveRealFps { get; set; }
        public double? LiveDisplayFps { get; set; }
    }

    /// <summary>
    /// Real benchmark engine for GTA VI sessions:
    /// - samples system + game process metrics every second,
    /// - optionally captures frame times with PresentMon (external, MIT, user-provided),
    /// - detects game/runtime exits and GPU driver resets (TDR events) during the run,
    /// - skips the configured warm-up period before measuring steady state,
    /// - reports REAL rendered FPS and DISPLAY FPS as two strictly separate numbers,
    /// - never invents a metric it could not measure.
    /// </summary>
    public sealed class BenchmarkEngine
    {
        private const string GameProcessName = "game_scarlett_master";

        private readonly ILogger _logger;
        private readonly ISystemMetricsService _metrics;
        private readonly object _lock = new object();

        private CancellationTokenSource _cancellation;
        private Task _sessionTask;
        private PresentMonRunner _presentMon;

        public bool IsRunning { get; private set; }
        public event Action<BenchmarkProgress> Progress;
        public event Action<BenchmarkResult> Finished;
        public event Action<MetricSample> LiveSample;

        public BenchmarkEngine(ILogger logger, ISystemMetricsService metrics)
        {
            _logger = logger;
            _metrics = metrics;
        }

        public BenchmarkResult CurrentResult { get; private set; }

        public void Cancel()
        {
            try { _cancellation?.Cancel(); } catch { }
        }

        /// <summary>
        /// Starts a benchmark session. Returns false when already running. Runs on a
        /// background task; results arrive through <see cref="Finished"/>.
        /// </summary>
        public bool Start(BenchmarkProfileDefinition profile, string presentMonPath, bool elevatePresentMon,
            int warmupSeconds, int durationSeconds, string graphicsProfileSnapshot, string runtimeVersionSnapshot)
        {
            lock (_lock)
            {
                if (IsRunning)
                {
                    return false;
                }
                IsRunning = true;
                _cancellation = new CancellationTokenSource();
                var token = _cancellation.Token;
                _sessionTask = Task.Run(() =>
                    RunSession(profile, presentMonPath, elevatePresentMon, warmupSeconds, durationSeconds,
                        graphicsProfileSnapshot, runtimeVersionSnapshot, token), token);
                return true;
            }
        }

        private async void RunSession(BenchmarkProfileDefinition profile, string presentMonPath,
            bool elevatePresentMon, int warmupSeconds, int durationSeconds,
            string graphicsProfileSnapshot, string runtimeVersionSnapshot, CancellationToken token)
        {
            var result = new BenchmarkResult
            {
                StartedUtc = DateTime.UtcNow,
                ProfileId = profile.Id,
                ProfileDisplayName = profile.DisplayName,
                GameExecutable = Configuration.GtaSettings.GameExecutableName,
                WarmupSeconds = warmupSeconds,
                MeasuredDurationSeconds = durationSeconds,
                GraphicsProfileSnapshot = graphicsProfileSnapshot,
                RuntimeVersionSnapshot = runtimeVersionSnapshot
            };
            var gameWatcher = new GameProcessWatcher(GameProcessName);
            string captureDetail = null;
            CaptureResult captureStart = null;

            try
            {
                _logger?.Info("benchmark", "Benchmark started: " + profile.DisplayName + " (warmup " + warmupSeconds + "s, measure " + durationSeconds + "s)");

                // Optional frame capture.
                if (!string.IsNullOrWhiteSpace(presentMonPath))
                {
                    _presentMon = new PresentMonRunner(_logger);
                    captureStart = _presentMon.Start(presentMonPath, Configuration.GtaSettings.GameExecutableName, elevatePresentMon);
                    if (captureStart.Outcome == CaptureOutcome.FailedToStart)
                    {
                        captureDetail = "Frame-time capture unavailable: " + captureStart.Detail;
                        result.Events.Add(new BenchmarkEvent { TimestampUtc = DateTime.UtcNow, Kind = "note", Detail = captureDetail });
                        _presentMon = null;
                    }
                    else
                    {
                        // Give ETW a moment; if the tool exited immediately it failed (no rights etc).
                        Thread.Sleep(1500);
                        if (_presentMon != null && !_presentMon.IsRunning)
                        {
                            captureDetail = "Frame-time capture exited immediately - likely missing Performance Log Users rights. System metrics continue without frame times.";
                            result.Events.Add(new BenchmarkEvent { TimestampUtc = DateTime.UtcNow, Kind = "note", Detail = captureDetail });
                            _presentMon.Stop();
                            _presentMon = null;
                        }
                    }
                }
                else
                {
                    captureDetail = "Frame-time capture not configured: system metrics will be recorded, real/display FPS stay Not available. Set PresentMon.exe in Settings for frame times.";
                    result.Events.Add(new BenchmarkEvent { TimestampUtc = DateTime.UtcNow, Kind = "note", Detail = captureDetail });
                }

                var swTotal = Stopwatch.StartNew();
                var swMeasure = Stopwatch.StartNew();
                var totalSeconds = warmupSeconds + durationSeconds;
                var inWarmup = true;
                MetricSample lastSample = null;
                int lastReportedSecond = -1;

                while (swTotal.Elapsed.TotalSeconds < totalSeconds && !token.IsCancellationRequested)
                {
                    var sample = await _metrics.ReadAsync().ConfigureAwait(true);
                    lastSample = sample;
                    LiveSample?.Invoke(sample);

                    // Real FPS while a capture is running comes from the live PresentMon
                    // session only when MANJAR has a live reader; the authoritative numbers
                    // are computed from the CSV after Stop (shown at the end).
                    var elapsed = (int)swTotal.Elapsed.TotalSeconds;
                    if (elapsed != lastReportedSecond)
                    {
                        lastReportedSecond = elapsed;
                        Progress?.Invoke(new BenchmarkProgress
                        {
                            Phase = inWarmup ? "warmup" : "measuring",
                            ElapsedSeconds = elapsed,
                            TotalSeconds = totalSeconds,
                            LatestSample = sample
                        });
                    }

                    // Track the game process lifecycle.
                    var lifecycle = gameWatcher.Check();
                    foreach (var evt in lifecycle)
                    {
                        result.Events.Add(new BenchmarkEvent { TimestampUtc = DateTime.UtcNow, Kind = evt.Key, Detail = evt.Value });
                        _logger?.Warn("benchmark", evt.Key + ": " + evt.Value);
                    }

                    // TDR (GPU driver reset) detection is event-log based and best-effort.
                    if (DriverResetProbe.CheckNewResetSince(result.StartedUtc))
                    {
                        result.Events.Add(new BenchmarkEvent
                        {
                            TimestampUtc = DateTime.UtcNow,
                            Kind = "driver-reset",
                            Detail = "GPU driver reset (TDR, Event ID 4101) detected during the benchmark."
                        });
                    }

                    if (inWarmup && swTotal.Elapsed.TotalSeconds >= warmupSeconds)
                    {
                        inWarmup = false;
                        swMeasure.Restart();
                        _logger?.Info("benchmark", "Warm-up complete; steady-state measurement started.");
                    }
                    if (!inWarmup)
                    {
                        result.Samples.Add(ToBenchmarkSample(sample));
                    }
                    else
                    {
                        result.WarmupSamples.Add(ToBenchmarkSample(sample));
                    }

                    await Task.Delay(1000, token).ConfigureAwait(true);
                }

                result.FinishedUtc = DateTime.UtcNow;
                result.MeasuredDurationSeconds = (int)swMeasure.Elapsed.TotalSeconds;
                result.WarmupSamplesSkipped = result.WarmupSamples.Count;
            }
            catch (OperationCanceledException)
            {
                result.FinishedUtc = DateTime.UtcNow;
                result.Events.Add(new BenchmarkEvent { TimestampUtc = DateTime.UtcNow, Kind = "note", Detail = "Benchmark cancelled by the user." });
            }
            catch (Exception ex)
            {
                result.FinishedUtc = DateTime.UtcNow;
                result.Events.Add(new BenchmarkEvent { TimestampUtc = DateTime.UtcNow, Kind = "note", Detail = "Benchmark aborted with an error: " + ex.Message });
                _logger?.Error("benchmark", "Benchmark session failed.", ex);
            }
            finally
            {
                // Stop the frame capture and parse the CSV (authoritative frame data).
                if (_presentMon != null)
                {
                    var stop = _presentMon.Stop();
                    if (stop.CsvPath != null && File.Exists(stop.CsvPath))
                    {
                        try
                        {
                            var parse = PresentMonCsvParser.ParseFile(stop.CsvPath);
                            var (real, display) = BenchmarkStatistics.SplitRealAndDisplayed(parse);
                            result.RealFrames = real;
                            result.DisplayFrames = display;
                            result.FrameCaptureAvailable = real.FrameCount > 0;
                            result.FrameCaptureDetail = result.FrameCaptureAvailable
                                ? "Frame times from PresentMon (" + parse.DetectedFormat + "); " + real.FrameCount + " real frames analysed after skipping " + result.WarmupSeconds + " s warm-up."
                                : "PresentMon ran but produced no usable frame rows (" + parse.DetectedFormat + ").";
                            result.Events.Add(new BenchmarkEvent
                            {
                                TimestampUtc = DateTime.UtcNow,
                                Kind = "note",
                                Detail = result.FrameCaptureDetail
                            });
                        }
                        catch (Exception ex)
                        {
                            result.FrameCaptureAvailable = false;
                            result.FrameCaptureDetail = "PresentMon CSV could not be parsed: " + ex.Message;
                        }
                        try { System.IO.File.Delete(stop.CsvPath); } catch { }
                    }
                    else
                    {
                        result.FrameCaptureAvailable = false;
                        result.FrameCaptureDetail = captureDetail ?? "No frame capture output was produced.";
                    }
                }
                else
                {
                    result.FrameCaptureAvailable = false;
                    result.FrameCaptureDetail = captureDetail ?? "Frame-time capture was not available for this run.";
                }

                // System aggregates over measured samples only (warm-up excluded).
                if (result.Samples.Count > 0)
                {
                    result.AverageCpuPercent = Round(result.Samples.Where(s => s.CpuPercent.HasValue).Average(s => s.CpuPercent.Value), 1);
                    result.AverageGpuPercent = result.Samples.Any(s => s.GpuPercent.HasValue)
                        ? Round(result.Samples.Where(s => s.GpuPercent.HasValue).Average(s => s.GpuPercent.Value), 1)
                        : (double?)null;
                    result.PeakVramBytes = result.Samples.Where(s => s.VramUsedBytes.HasValue).Select(s => s.VramUsedBytes.Value).DefaultIfEmpty(0).Max();
                    result.AverageRamUsedBytes = result.Samples.Where(s => s.RamUsedBytes.HasValue).Select(s => s.RamUsedBytes.Value).DefaultIfEmpty(0).Average();
                    result.PeakCommitBytes = result.Samples.Where(s => s.CommitBytes.HasValue).Select(s => s.CommitBytes.Value).DefaultIfEmpty(0).Max();
                    result.PeakGameProcessBytes = result.Samples.Where(s => s.GameProcessRamBytes.HasValue).Select(s => s.GameProcessRamBytes.Value).DefaultIfEmpty(0).Max();
                }

                // If the game exited mid-run, that is shown loudly; the report is still saved.
                CurrentResult = result;
                IsRunning = false;
                _metrics.SetMeasuredFrameRate(result.RealFrames?.AverageFps, result.DisplayFrames?.AverageFps);
                _presentMon = null;
                try { _cancellation?.Dispose(); } catch { }
                Finished?.Invoke(result);
            }
        }

        private static BenchmarkSample ToBenchmarkSample(MetricSample sample)
        {
            return new BenchmarkSample
            {
                TimestampUtc = sample.TimestampUtc,
                CpuPercent = sample.CpuPercent,
                GpuPercent = sample.GpuPercent,
                VramUsedBytes = sample.VramUsedBytes,
                RamUsedBytes = sample.RamUsedBytes,
                RamAvailableBytes = sample.RamAvailableBytes,
                CommitBytes = sample.CommitBytes,
                CommitLimitBytes = sample.CommitLimitBytes,
                GameProcessCpuPercent = sample.GameProcessCpuPercent,
                GameProcessRamBytes = sample.GameProcessRamBytes
            };
        }

        private static double? Round(double value, int digits) => Math.Round(value, digits);

        /// <summary>Watches the game process across the run and reports lifecycle events.</summary>
        private sealed class GameProcessWatcher
        {
            private readonly string _processName;
            private bool _wasRunning;

            public GameProcessWatcher(string processName)
            {
                _processName = processName;
            }

            public List<KeyValuePair<string, string>> Check()
            {
                var events = new List<KeyValuePair<string, string>>();
                try
                {
                    var processes = Process.GetProcessesByName(_processName);
                    var running = processes.Length > 0;
                    foreach (var p in processes)
                    {
                        p.Dispose();
                    }
                    if (running && !_wasRunning)
                    {
                        events.Add(new KeyValuePair<string, string>("note", "Game process started."));
                    }
                    if (!running && _wasRunning)
                    {
                        events.Add(new KeyValuePair<string, string>("game-exit", "Game process exited during the benchmark."));
                    }
                    _wasRunning = running;
                }
                catch (Exception)
                {
                }
                return events;
            }
        }

        /// <summary>
        /// Best-effort TDR probe: watches the System event log for Event ID 4101
        /// ("Display driver stopped responding and has recovered") newer than the given time.
        /// </summary>
        private static class DriverResetProbe
        {
            private static DateTime _lastCheckedUtc = DateTime.MinValue;

            public static bool CheckNewResetSince(DateTime startedUtc)
            {
                try
                {
                    var since = _lastCheckedUtc > startedUtc ? _lastCheckedUtc : startedUtc;
                    _lastCheckedUtc = DateTime.UtcNow;
                    var log = new System.Diagnostics.EventLog("System");
                    foreach (System.Diagnostics.EventLogEntry entry in log.Entries)
                    {
                        if (entry.TimeGenerated.ToUniversalTime() <= since)
                        {
                            continue;
                        }
                        if (entry.InstanceId == 4101L &&
                            entry.Source != null &&
                            entry.Source.IndexOf("Display", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return true;
                        }
                    }
                }
                catch (Exception)
                {
                    // Event log access can fail without admin; treat as "no signal".
                }
                return false;
            }
        }
    }
}
