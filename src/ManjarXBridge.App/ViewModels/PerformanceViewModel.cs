using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.Benchmark;
using ManjarXBridge.Core.Helpers;
using ManjarXBridge.Core.Hardware;
using ManjarXBridge.Core.Launcher;
using ManjarXBridge.Core.Mvvm;
using ManjarXBridge.Core.Performance;

namespace ManjarXBridge.App.ViewModels
{
    /// <summary>Selection wrapper for a performance profile definition.</summary>
    public sealed class ProfileOptionViewModel : ObservableObject
    {
        private bool _selected;

        public ProfileOptionViewModel(PerformanceProfileDefinition definition)
        {
            Definition = definition;
        }

        public PerformanceProfileDefinition Definition { get; }
        public string DisplayName => Definition.DisplayName;
        public string Description => Definition.Description;

        public bool Selected
        {
            get => _selected;
            set => Set(ref _selected, value);
        }
    }

    /// <summary>Wrapper for one benchmark scene profile.</summary>
    public sealed class BenchmarkProfileOptionViewModel : ObservableObject
    {
        private bool _selected;

        public BenchmarkProfileOptionViewModel(BenchmarkProfileDefinition definition)
        {
            Definition = definition;
        }

        public BenchmarkProfileDefinition Definition { get; }
        public string DisplayName => Definition.DisplayName;
        public string Detail => Definition.OutputResolution + " - warm-up " + Definition.WarmupSeconds + " s, measure " + Definition.DurationSeconds + " s";

        public bool Selected
        {
            get => _selected;
            set => Set(ref _selected, value);
        }
    }

    /// <summary>Formatted row of a saved benchmark result (for the compare table).</summary>
    public sealed class BenchmarkResultRowViewModel
    {
        public string Stamp { get; }
        public string Profile { get; }
        public string RealFps { get; }
        public string OnePercentLow { get; }
        public string DisplayFps { get; }
        public string FrameCapture { get; }

        public BenchmarkResultRowViewModel(BenchmarkResult result)
        {
            Stamp = result.FinishedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            Profile = result.ProfileDisplayName;
            RealFps = result.RealFrames?.AverageFps.HasValue == true ? Math.Round(result.RealFrames.AverageFps.Value, 1).ToString() : "N/A";
            OnePercentLow = result.RealFrames?.OnePercentLowFps.HasValue == true ? Math.Round(result.RealFrames.OnePercentLowFps.Value, 1).ToString() : "N/A";
            DisplayFps = result.DisplayFrames?.AverageFps.HasValue == true ? Math.Round(result.DisplayFrames.AverageFps.Value, 1).ToString() : "N/A";
            FrameCapture = result.FrameCaptureAvailable ? "PresentMon" : "no frame capture";
        }
    }

    public sealed class PerformanceViewModel : ViewModelBase
    {
        private MetricSample _sample;
        private GameProcessStatus _runningStatus;
        private ObservableCollection<ProfileOptionViewModel> _profiles;
        private PerformanceProfileKind _selectedProfile;
        private string _saveStateText = "";

        private ObservableCollection<BenchmarkProfileOptionViewModel> _benchmarkProfiles;
        private string _benchmarkStateText = "Idle";
        private string _benchmarkPhaseText = "";
        private int _benchmarkPercent;
        private BenchmarkResult _lastResult;
        private ObservableCollection<BenchmarkResultRowViewModel> _history =
            new ObservableCollection<BenchmarkResultRowViewModel>();
        private bool _isBenchmarkRunning;

        public PerformanceViewModel()
        {
            Profiles = new ObservableCollection<ProfileOptionViewModel>(
                PerformanceProfileCatalog.All.Select(d => new ProfileOptionViewModel(d)));
            _selectedProfile = ServiceHub.Settings.Current.Performance.SelectedProfile;
            SyncSelection();

            SelectProfileCommand = new RelayCommand(o =>
            {
                var option = o as ProfileOptionViewModel;
                if (option == null)
                {
                    return;
                }
                SelectedProfile = option.Definition.Kind;
                SyncSelection();
            });

            SaveProfileCommand = new RelayCommand(() =>
            {
                ServiceHub.Settings.Current.Performance.SelectedProfile = SelectedProfile;
                ServiceHub.Settings.Save(ServiceHub.Settings.Current);
                SaveStateText = "Profile selection saved. This is stored configuration only - nothing was applied to the system.";
                ServiceHub.Log.Info("performance", "Performance profile selected: " + SelectedProfile);
            });

            BenchmarkProfiles = new ObservableCollection<BenchmarkProfileOptionViewModel>(
                BenchmarkProfileCatalog.All.Select(p => new BenchmarkProfileOptionViewModel(p)));
            var selectedBenchmark = ServiceHub.Settings.Current.Benchmark.SelectedBenchmarkProfile;
            foreach (var option in BenchmarkProfiles)
            {
                option.Selected = option.Definition.Id == selectedBenchmark;
            }

            StartBenchmarkCommand = new RelayCommand(StartBenchmark, () => !_isBenchmarkRunning);
            StopBenchmarkCommand = new RelayCommand(() => ServiceHub.Benchmark.Cancel(), () => _isBenchmarkRunning);
            SaveResultCommand = new RelayCommand(SaveResult, () => _lastResult != null && !_isBenchmarkRunning);
            SelectBenchmarkCommand = new RelayCommand(o =>
            {
                var option = o as BenchmarkProfileOptionViewModel;
                if (option == null)
                {
                    return;
                }
                foreach (var candidate in BenchmarkProfiles)
                {
                    candidate.Selected = candidate == option;
                }
                ServiceHub.Settings.Current.Benchmark.SelectedBenchmarkProfile = option.Definition.Id;
                ServiceHub.Settings.Save(ServiceHub.Settings.Current);
            });

            ServiceHub.LiveTick.MetricsSampled += sample => Sample = sample;
            ServiceHub.LiveTick.GameStatusSampled += status => RunningStatus = status;
            ServiceHub.Benchmark.Progress += OnBenchmarkProgress;
            ServiceHub.Benchmark.Finished += OnBenchmarkFinished;
            ServiceHub.Benchmark.LiveSample += sample => Sample = sample;
        }

        // ---------- v0.3.0 live charts (real samples only, bounded history) ----------

        private readonly List<double> _gpuHistory = new List<double>();
        private readonly List<double> _ramHistory = new List<double>();
        private readonly List<double> _cpuHistory = new List<double>();
        private readonly List<double> _frameTimeHistory = new List<double>();
        private const int MaxHistoryPoints = 90;

        private double[] _gpuSeries = new double[0];
        private double[] _ramSeries = new double[0];
        private double[] _cpuSeries = new double[0];
        private double[] _frameTimeSeries = new double[0];

        /// <summary>GPU utilization history (0-100). Empty until live samples arrive.</summary>
        public double[] GpuSeries
        {
            get => _gpuSeries;
            private set => Set(ref _gpuSeries, value);
        }

        /// <summary>RAM usage history (0-100).</summary>
        public double[] RamSeries
        {
            get => _ramSeries;
            private set => Set(ref _ramSeries, value);
        }

        /// <summary>CPU utilization history (0-100).</summary>
        public double[] CpuSeries
        {
            get => _cpuSeries;
            private set => Set(ref _cpuSeries, value);
        }

        /// <summary>Frame-time history in ms - filled only by a real PresentMon capture.</summary>
        public double[] FrameTimeSeries
        {
            get => _frameTimeSeries;
            private set => Set(ref _frameTimeSeries, value);
        }

        public bool HasFrameCapture => FrameTimeSeries.Length > 0;

        public string FrameCaptureStateText => HasFrameCapture
            ? "Live frame times from the active PresentMon capture."
            : "No live frame-time capture running - frame metrics are honestly unavailable. Start a benchmark to measure real FPS.";

        private void PushSample(MetricSample sample)
        {
            _gpuHistory.Add(sample.GpuCountersAvailable && sample.GpuPercent.HasValue ? Math.Max(0, Math.Min(100, sample.GpuPercent.Value)) : 0);
            _ramHistory.Add(sample.RamUsedPercent.HasValue ? Math.Max(0, Math.Min(100, sample.RamUsedPercent.Value)) : 0);
            _cpuHistory.Add(sample.CpuPercent.HasValue ? Math.Max(0, Math.Min(100, sample.CpuPercent.Value)) : 0);
            TrimHistory(_gpuHistory);
            TrimHistory(_ramHistory);
            TrimHistory(_cpuHistory);
            GpuSeries = _gpuHistory.ToArray();
            RamSeries = _ramHistory.ToArray();
            CpuSeries = _cpuHistory.ToArray();
        }

        private void PushFrameTimes(System.Collections.Generic.IEnumerable<double> frameTimesMs)
        {
            _frameTimeHistory.AddRange(frameTimesMs);
            while (_frameTimeHistory.Count > MaxHistoryPoints)
            {
                _frameTimeHistory.RemoveAt(0);
            }
            FrameTimeSeries = _frameTimeHistory.ToArray();
            Raise(nameof(HasFrameCapture));
            Raise(nameof(FrameCaptureStateText));
        }

        private static void TrimHistory(List<double> list)
        {
            while (list.Count > MaxHistoryPoints)
            {
                list.RemoveAt(0);
            }
        }

        public RelayCommand SelectProfileCommand { get; }
        public RelayCommand SaveProfileCommand { get; }
        public RelayCommand SelectBenchmarkCommand { get; }
        public RelayCommand StartBenchmarkCommand { get; }
        public RelayCommand StopBenchmarkCommand { get; }
        public RelayCommand SaveResultCommand { get; }

        public MetricSample Sample
        {
            get => _sample;
            private set
            {
                if (Set(ref _sample, value))
                {
                    PushSample(value);
                    Raise(nameof(GpuNote));
                    Raise(nameof(VramDetailText));
                    Raise(nameof(RamDetailText));
                    Raise(nameof(CommitDetailText));
                    Raise(nameof(RealFpsText));
                    Raise(nameof(DisplayFpsText));
                    Raise(nameof(GameProcessText));
                }
            }
        }

        public GameProcessStatus RunningStatus
        {
            get => _runningStatus;
            private set
            {
                if (Set(ref _runningStatus, value))
                {
                    Raise(nameof(RunningProcessText));
                    Raise(nameof(IsGameRunningNow));
                }
            }
        }

        public ObservableCollection<ProfileOptionViewModel> Profiles
        {
            get => _profiles;
            private set => Set(ref _profiles, value);
        }

        public PerformanceProfileKind SelectedProfile
        {
            get => _selectedProfile;
            private set => Set(ref _selectedProfile, value);
        }

        public string SaveStateText
        {
            get => _saveStateText;
            set => Set(ref _saveStateText, value);
        }

        public ObservableCollection<BenchmarkProfileOptionViewModel> BenchmarkProfiles
        {
            get => _benchmarkProfiles;
            private set => Set(ref _benchmarkProfiles, value);
        }

        public string BenchmarkStateText
        {
            get => _benchmarkStateText;
            private set => Set(ref _benchmarkStateText, value);
        }

        public string BenchmarkPhaseText
        {
            get => _benchmarkPhaseText;
            private set => Set(ref _benchmarkPhaseText, value);
        }

        public int BenchmarkPercent
        {
            get => _benchmarkPercent;
            private set => Set(ref _benchmarkPercent, value);
        }

        public BenchmarkResult LastResult
        {
            get => _lastResult;
            private set
            {
                if (Set(ref _lastResult, value))
                {
                    Raise(nameof(LastResultSummary));
                    Raise(nameof(LastResultRealFps));
                    Raise(nameof(LastResultOnePercentLow));
                    Raise(nameof(LastResultDisplayFps));
                    Raise(nameof(LastResultFrameDetail));
                    Raise(nameof(LastResultEvents));
                }
            }
        }

        public ObservableCollection<BenchmarkResultRowViewModel> History
        {
            get => _history;
            private set => Set(ref _history, value);
        }

        public bool IsBenchmarkRunning
        {
            get => _isBenchmarkRunning;
            private set
            {
                if (Set(ref _isBenchmarkRunning, value))
                {
                    ((RelayCommand)StartBenchmarkCommand).RaiseCanExecuteChanged();
                    ((RelayCommand)StopBenchmarkCommand).RaiseCanExecuteChanged();
                    ((RelayCommand)SaveResultCommand).RaiseCanExecuteChanged();
                }
            }
        }

        // ---------- live metric texts ----------

        public string GpuNote
        {
            get
            {
                if (Sample == null || !Sample.GpuCountersAvailable)
                {
                    return "GPU utilization is not available right now: no \"GPU Engine\" engtype_3D counters could be read. The launcher will not invent a value. (v0.2.0: 3D-engine instances are now aggregated correctly and refresh automatically.)";
                }
                return "GPU utilization aggregated from Windows \"GPU Engine\" engtype_3D counters (all processes, capped at 100%).";
            }
        }

        public string VramDetailText
        {
            get
            {
                var sample = Sample;
                if (sample == null || !sample.VramCountersAvailable || !sample.VramUsedBytes.HasValue)
                {
                    return "VRAM usage is not available right now: no adapter-level \"GPU Adapter Memory\" counters could be read. The launcher will not invent a value.";
                }
                return ByteFormatter.FormatBytes(sample.VramUsedBytes.Value) + " dedicated VRAM in use (adapter-level counters).";
            }
        }

        public string RamDetailText
        {
            get
            {
                var sample = Sample;
                if (sample == null || !sample.RamUsedBytes.HasValue || !sample.RamTotalBytes.HasValue)
                {
                    return "Unknown";
                }
                return ByteFormatter.FormatBytes(sample.RamUsedBytes.Value) + " / " +
                       ByteFormatter.FormatBytes(sample.RamTotalBytes.Value) +
                       (sample.RamAvailableBytes.HasValue ? "  |  " + ByteFormatter.FormatBytes(sample.RamAvailableBytes.Value) + " free" : "");
            }
        }

        public string CommitDetailText
        {
            get
            {
                var sample = Sample;
                if (sample == null || !sample.CommitBytes.HasValue || !sample.CommitLimitBytes.HasValue)
                {
                    return "Commit charge could not be read.";
                }
                return ByteFormatter.FormatBytes(sample.CommitBytes.Value) + " committed / " +
                       ByteFormatter.FormatBytes(sample.CommitLimitBytes.Value) + " limit (RAM + page files).";
            }
        }

        public string RealFpsText => Sample?.RealFps.HasValue == true
            ? Math.Round(Sample.RealFps.Value, 1) + " FPS"
            : "Not measured";

        public string DisplayFpsText => Sample?.DisplayFps.HasValue == true
            ? Math.Round(Sample.DisplayFps.Value, 1) + " FPS"
            : "Not measured";

        public string GameProcessText
        {
            get
            {
                var sample = Sample;
                if (sample == null || (!sample.GameProcessCpuPercent.HasValue && !sample.GameProcessRamBytes.HasValue))
                {
                    return "game_scarlett_master.exe is not running (or not yet sampled).";
                }
                var cpu = sample.GameProcessCpuPercent.HasValue ? Math.Round(sample.GameProcessCpuPercent.Value, 1) + "% CPU" : "";
                var ram = sample.GameProcessRamBytes.HasValue ? ByteFormatter.FormatBytes(sample.GameProcessRamBytes.Value) + " private" : "";
                return string.Join(" | ", new[] { cpu, ram }.Where(s => s.Length > 0));
            }
        }

        public string RunningProcessText
        {
            get
            {
                if (RunningStatus == null || !RunningStatus.IsRunning)
                {
                    return "The GTA VI executable is not running.";
                }
                var uptime = "";
                if (RunningStatus.StartTimeUtc.HasValue)
                {
                    var elapsed = DateTime.UtcNow - RunningStatus.StartTimeUtc.Value;
                    uptime = "  |  up " + (int)elapsed.TotalMinutes + "m " + elapsed.Seconds + "s";
                }
                return RunningStatus.ProcessName + " (PID " + RunningStatus.ProcessId + ")" + uptime;
            }
        }

        public bool IsGameRunningNow => RunningStatus != null && RunningStatus.IsRunning;

        // ---------- benchmark ----------

        public string LastResultSummary => LastResult == null
            ? "No benchmark has been run yet."
            : LastResult.ProfileDisplayName + " - " + LastResult.FinishedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

        public string LastResultRealFps => LastResult?.RealFrames?.AverageFps.HasValue == true
            ? Math.Round(LastResult.RealFrames.AverageFps.Value, 2).ToString()
            : "N/A";

        public string LastResultOnePercentLow => LastResult?.RealFrames?.OnePercentLowFps.HasValue == true
            ? Math.Round(LastResult.RealFrames.OnePercentLowFps.Value, 2).ToString()
            : "N/A";

        public string LastResultDisplayFps => LastResult?.DisplayFrames?.AverageFps.HasValue == true
            ? Math.Round(LastResult.DisplayFrames.AverageFps.Value, 2).ToString()
            : "N/A";

        public string LastResultFrameDetail => LastResult?.FrameCaptureDetail ?? "";

        public string LastResultEvents => LastResult != null && LastResult.Events.Count > 0
            ? string.Join("\n", LastResult.Events.Select(e => "[" + e.TimestampUtc.ToLocalTime().ToString("HH:mm:ss") + "] " + e.Kind + ": " + e.Detail))
            : "";

        public override void OnNavigatedTo()
        {
            base.OnNavigatedTo();
            ReloadHistory();
        }

        private void ReloadHistory()
        {
            try
            {
                var results = ServiceHub.BenchmarkStore.LoadAll()
                    .OrderByDescending(r => r.FinishedUtc)
                    .Take(20)
                    .Select(r => new BenchmarkResultRowViewModel(r))
                    .ToList();
                History = new ObservableCollection<BenchmarkResultRowViewModel>(results);
            }
            catch (Exception ex)
            {
                ServiceHub.Log.Warn("benchmark", "Loading benchmark history failed.", ex);
            }
        }

        private void StartBenchmark()
        {
            var option = BenchmarkProfiles.FirstOrDefault(p => p.Selected) ?? BenchmarkProfiles[0];
            var settings = ServiceHub.Settings.Current.Benchmark;
            settings.SelectedBenchmarkProfile = option.Definition.Id;
            ServiceHub.Settings.Save(ServiceHub.Settings.Current);

            var runtimeVersion = ServiceHub.Settings.Current.Gta.InstalledRuntimeVersion;
            var graphicsProfile = ServiceHub.Settings.Current.Gta.SelectedGtaProfile;
            var started = ServiceHub.Benchmark.Start(
                option.Definition,
                settings.PresentMonPath,
                settings.ElevatePresentMon,
                option.Definition.WarmupSeconds,
                option.Definition.DurationSeconds,
                graphicsProfile,
                runtimeVersion);
            if (started)
            {
                IsBenchmarkRunning = true;
                BenchmarkStateText = "Benchmark running: " + option.Definition.DisplayName;
                BenchmarkPhaseText = "Starting...";
                BenchmarkPercent = 0;
                ServiceHub.Log.Info("benchmark", "Benchmark started by user: " + option.Definition.Id);
            }
        }

        private void OnBenchmarkProgress(BenchmarkProgress progress)
        {
            BenchmarkPhaseText = (progress.Phase == "warmup" ? "Warm-up (ignored in results): " : "Measuring: ") +
                                 progress.ElapsedSeconds + "s / " + progress.TotalSeconds + "s";
            BenchmarkPercent = (int)Math.Min(100, progress.ElapsedSeconds * 100.0 / Math.Max(1, progress.TotalSeconds));
        }

        private void OnBenchmarkFinished(BenchmarkResult result)
        {
            LastResult = result;
            IsBenchmarkRunning = false;
            BenchmarkStateText = result.FrameCaptureAvailable
                ? "Finished - measured with PresentMon frame capture."
                : "Finished - system metrics only (no frame-time capture).";
            BenchmarkPhaseText = "";
            BenchmarkPercent = 100;
            ServiceHub.Log.Info("benchmark", "Benchmark finished: " + result.ProfileId +
                (result.RealFrames?.AverageFps.HasValue == true ? " real avg " + result.RealFrames.AverageFps.Value : ""));
            ReloadHistory();
        }

        private void SaveResult()
        {
            if (LastResult == null)
            {
                return;
            }
            try
            {
                var path = ServiceHub.BenchmarkStore.Save(LastResult, out var htmlPath);
                BenchmarkStateText = "Saved: " + path + " (+" + System.IO.Path.GetFileName(htmlPath) + ")";
            }
            catch (Exception ex)
            {
                BenchmarkStateText = "Saving failed: " + ex.Message;
                ServiceHub.Log.Error("benchmark", "Saving benchmark result failed.", ex);
            }
        }

        private void SyncSelection()
        {
            foreach (var profile in Profiles)
            {
                profile.Selected = profile.Definition.Kind == _selectedProfile;
            }
        }
    }
}
