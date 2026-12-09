using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.Logging;

namespace ManjarXBridge.App.ViewModels
{
    /// <summary>One formatted line in the Logs page.</summary>
    public sealed class LogLine
    {
        public DateTime TimestampUtc { get; set; }
        public LogLevel Level { get; set; }
        public string TimeText { get; set; }
        public string LevelText { get; set; }
        public string Category { get; set; }
        public string Message { get; set; }

        public static LogLine From(LogEvent e)
        {
            return new LogLine
            {
                TimestampUtc = e.TimestampUtc,
                Level = e.Level,
                TimeText = e.TimestampUtc.ToLocalTime().ToString("HH:mm:ss.fff"),
                LevelText = e.Level.ToString().ToUpperInvariant(),
                Category = e.Category,
                Message = e.ExceptionText != null ? e.Message + "  ||  " + e.ExceptionText : e.Message
            };
        }
    }

    public sealed class LogsViewModel : ViewModelBase
    {
        private const int MaxDisplayedLines = 800;

        private readonly SynchronizationContext _context;
        private ObservableCollection<LogLine> _lines = new ObservableCollection<LogLine>();
        private int _minimumLevel = (int)LogLevel.Trace;
        private bool _autoscroll = true;
        private bool _liveTail;

        public LogsViewModel()
        {
            _context = SynchronizationContext.Current ?? new SynchronizationContext();
            RefreshCommand = new Core.Mvvm.RelayCommand(() => LoadFromMemory());
            ClearCommand = new Core.Mvvm.RelayCommand(ClearLog,
                () => Lines.Count > 0);
            OpenFolderCommand = new Core.Mvvm.RelayCommand(() =>
            {
                try
                {
                    var dir = ServiceHub.Settings.LogsDirectory;
                    if (!System.IO.Directory.Exists(dir))
                    {
                        System.IO.Directory.CreateDirectory(dir);
                    }
                    System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
                }
                catch (Exception ex)
                {
                    ServiceHub.Log.Warn("logs", "Could not open log folder.", ex);
                }
            });
            ExportDiagnosticsCommand = new Core.Mvvm.RelayCommand(ExportDiagnostics);

            ServiceHub.Log.Emitted += OnEmitted;

            SetLevelCommand = new Core.Mvvm.RelayCommand(o =>
            {
                if (int.TryParse(o as string, out var level))
                {
                    MinimumLevel = level;
                }
            });
        }

        public Core.Mvvm.RelayCommand RefreshCommand { get; }
        public Core.Mvvm.RelayCommand ClearCommand { get; }
        public Core.Mvvm.RelayCommand OpenFolderCommand { get; }
        public Core.Mvvm.RelayCommand ExportDiagnosticsCommand { get; }
        public Core.Mvvm.RelayCommand SetLevelCommand { get; }

        /// <summary>
        /// Builds a diagnostic report from real data (hardware, runtime, game detection,
        /// memory, recent errors) and writes it as JSON where the user chooses. Contains
        /// no game assets, no personal files and no credentials (logging redacts tokens).
        /// </summary>
        private void ExportDiagnostics()
        {
            try
            {
                var path = ServiceHub.Dialogs.SaveFile("Export diagnostics report",
                    "JSON reports (*.json)|*.json",
                    "manjar-diagnostics-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".json");
                if (string.IsNullOrWhiteSpace(path))
                {
                    return;
                }

                var collector = new ManjarXBridge.GtaSupport.Diagnostics.DiagnosticsCollector(ServiceHub.Log);
                var hardware = ServiceHub.SystemState.LatestSnapshot;
                var runtime = ServiceHub.OldWolf.Detect();
                var game = ServiceHub.GtaInstallation.Validate();
                var memory = ServiceHub.MemoryStatus.ReadFresh();

                object benchmarkSummary = null;
                var lastBenchmark = ServiceHub.BenchmarkStore.LoadAll()
                    .OrderByDescending(r => r.FinishedUtc)
                    .FirstOrDefault();
                if (lastBenchmark != null)
                {
                    benchmarkSummary = new
                    {
                        lastBenchmark.ProfileId,
                        lastBenchmark.FinishedUtc,
                        lastBenchmark.FrameCaptureAvailable,
                        RealAvgFps = lastBenchmark.RealFrames?.AverageFps,
                        DisplayAvgFps = lastBenchmark.DisplayFrames?.AverageFps
                    };
                }

                var report = collector.Build(
                    ServiceHub.Version,
                    hardware,
                    runtime,
                    game,
                    memory,
                    new
                    {
                        ServiceHub.Settings.Current.Gta.SelectedGtaProfile,
                        GraphicsProfiles = ServiceHub.Settings.Current.Gta.GraphicsProfiles
                    },
                    benchmarkSummary,
                    ServiceHub.Log.Memory != null
                        ? ServiceHub.Log.Memory.Snapshot()
                            .Where(e => e.Level >= LogLevel.Error)
                            .Select(e => e.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss") + " [" + e.Level + "] " + e.Category + ": " + e.Message)
                        : null);

                System.IO.File.WriteAllText(path,
                    Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented));
                ServiceHub.Log.Info("logs", "Diagnostics exported to " + path);
                ServiceHub.Dialogs.Alert("Diagnostics exported", "Report written to:\n" + path);
            }
            catch (Exception ex)
            {
                ServiceHub.Log.Error("logs", "Diagnostics export failed.", ex);
                ServiceHub.Dialogs.Alert("Export failed", ex.Message);
            }
        }

        public ObservableCollection<LogLine> Lines
        {
            get => _lines;
            private set
            {
                if (Set(ref _lines, value))
                {
                    Raise(nameof(LineCountText));
                    ((Core.Mvvm.RelayCommand)ClearCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public string LineCountText => Lines.Count + " line(s) shown";

        public bool Autoscroll
        {
            get => _autoscroll;
            set => Set(ref _autoscroll, value);
        }

        public bool LiveTail
        {
            get => _liveTail;
            set => Set(ref _liveTail, value);
        }

        /// <summary>0 = all, 2 = info+, 3 = warnings+, 4 = errors+.</summary>
        public int MinimumLevel
        {
            get => _minimumLevel;
            set
            {
                if (Set(ref _minimumLevel, value))
                {
                    LoadFromMemory();
                }
            }
        }

        public bool IsLive => ServiceHub.Settings.Current.General.LiveLogTail;

        public string LogFilePath => System.IO.Path.Combine(ServiceHub.Settings.LogsDirectory, "launcher.log");

        public override void OnNavigatedTo()
        {
            base.OnNavigatedTo();
            LiveTail = ServiceHub.Settings.Current.General.LiveLogTail;
            LoadFromMemory();
        }

        private void OnEmitted(LogEvent e)
        {
            if (!ServiceHub.Settings.Current.General.LiveLogTail)
            {
                return;
            }
            if ((int)e.Level < MinimumLevel)
            {
                return;
            }
            _context.Post(_ =>
            {
                Lines.Add(LogLine.From(e));
                Trim();
                Raise(nameof(LineCountText));
            }, null);
        }

        private void LoadFromMemory()
        {
            var memory = ServiceHub.Log.Memory;
            var events = memory != null ? memory.Snapshot() : new System.Collections.Generic.List<LogEvent>();
            var lines = events
                .Where(e => (int)e.Level >= MinimumLevel)
                .Select(LogLine.From)
                .ToList();
            Lines = new ObservableCollection<LogLine>(lines);
            Raise(nameof(LineCountText));
        }

        private void Trim()
        {
            while (Lines.Count > MaxDisplayedLines)
            {
                Lines.RemoveAt(0);
            }
        }

        private void ClearLog()
        {
            if (!ServiceHub.Dialogs.Confirm("Clear log",
                "Truncate launcher.log? Old rotated files are kept.", "Clear"))
            {
                return;
            }
            ServiceHub.Log.FileSink?.Clear();
            ServiceHub.Log.Memory?.Clear();
            LoadFromMemory();
            ServiceHub.Log.Info("logs", "Log cleared by user.");
        }
    }
}
