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
        public Core.Mvvm.RelayCommand SetLevelCommand { get; }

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
