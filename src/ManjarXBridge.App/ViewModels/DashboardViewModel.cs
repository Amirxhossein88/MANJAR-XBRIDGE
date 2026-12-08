using System;
using System.Threading.Tasks;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.App.Services;
using ManjarXBridge.Core.Helpers;
using ManjarXBridge.Core.Hardware;
using ManjarXBridge.Core.Launcher;
using ManjarXBridge.Core.Mvvm;

namespace ManjarXBridge.App.ViewModels
{
    public sealed class DashboardViewModel : ViewModelBase
    {
        private HardwareSnapshot _snapshot;
        private bool _isRefreshing;
        private string _lastRefreshText = "Not refreshed yet";
        private string _statusText = "Ready";
        private Core.Games.GameEntry _selectedGame;
        private bool _isGameRunning;
        private double? _liveCpu;
        private double? _liveRam;

        public DashboardViewModel()
        {
            RefreshCommand = new AsyncRelayCommand(() => RefreshAsync());

            LaunchCommand = new RelayCommand(() =>
            {
                var game = Library.SelectedGame;
                if (game == null)
                {
                    Dialogs.Alert("No game selected", "Add or select a game in the Game Library first.");
                    return;
                }
                var outcome = Launcher.Launch(game);
                if (!outcome.Success)
                {
                    Dialogs.Alert(outcome.ErrorTitle, outcome.ErrorMessage);
                }
            }, () => Library.SelectedGame != null && !IsGameRunning);

            SystemState.SnapshotUpdated += snap => { Snapshot = snap; StatusText = "System ready"; };
            LiveTick.MetricsSampled += sample =>
            {
                LiveCpu = sample.CpuPercent;
                LiveRam = sample.RamUsedPercent;
            };
            LiveTick.GameStatusSampled += status => IsGameRunning = status.IsRunning;
            Library.LibraryChanged += () =>
            {
                SelectedGame = Library.SelectedGame;
                Raise(nameof(HasSelectedGame));
                ((RelayCommand)LaunchCommand).RaiseCanExecuteChanged();
            };
        }

        private static SystemStateService SystemState => ServiceHub.SystemState;
        private static LiveTickService LiveTick => ServiceHub.LiveTick;
        private static GameLibraryService Library => ServiceHub.Library;
        private static IGameLaunchService Launcher => ServiceHub.Launcher;
        private static IDialogService Dialogs => ServiceHub.Dialogs;

        public AsyncRelayCommand RefreshCommand { get; }
        public RelayCommand LaunchCommand { get; }

        public HardwareSnapshot Snapshot
        {
            get => _snapshot;
            private set
            {
                if (Set(ref _snapshot, value))
                {
                    Raise(nameof(CapturedText));
                    Raise(nameof(DetectionMsText));
                    Raise(nameof(HasGpu));
                    Raise(nameof(PrimaryGpu));
                    Raise(nameof(HasWarnings));
                    Raise(nameof(WarningCountText));
                }
            }
        }

        public bool IsRefreshing
        {
            get => _isRefreshing;
            private set
            {
                if (Set(ref _isRefreshing, value))
                {
                    ((AsyncRelayCommand)RefreshCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public string LastRefreshText
        {
            get => _lastRefreshText;
            private set => Set(ref _lastRefreshText, value);
        }

        public string StatusText
        {
            get => _statusText;
            private set => Set(ref _statusText, value);
        }

        public Core.Games.GameEntry SelectedGame
        {
            get => _selectedGame;
            private set => Set(ref _selectedGame, value);
        }

        public bool HasSelectedGame => SelectedGame != null;

        public bool IsGameRunning
        {
            get => _isGameRunning;
            private set
            {
                if (Set(ref _isGameRunning, value))
                {
                    Raise(nameof(GameStatusText));
                    ((RelayCommand)LaunchCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public string GameStatusText => IsGameRunning ? "Running" : "Not running";

        public double? LiveCpu
        {
            get => _liveCpu;
            private set
            {
                if (Set(ref _liveCpu, value))
                {
                    Raise(nameof(LiveCpuText));
                }
            }
        }

        public double? LiveRam
        {
            get => _liveRam;
            private set
            {
                if (Set(ref _liveRam, value))
                {
                    Raise(nameof(LiveRamText));
                }
            }
        }

        public string LiveCpuText => LiveCpu.HasValue ? Math.Round(LiveCpu.Value) + "% CPU" : "CPU N/A";
        public string LiveRamText => LiveRam.HasValue ? Math.Round(LiveRam.Value) + "% RAM" : "RAM N/A";

        public string CapturedText => Snapshot == null
            ? "-"
            : Snapshot.CapturedUtc.ToLocalTime().ToString("HH:mm:ss");
        public string DetectionMsText => Snapshot == null ? "-" : Snapshot.DetectionMs + " ms";
        public bool HasGpu => Snapshot != null && Snapshot.Gpus.Count > 0;
        public GpuInfo PrimaryGpu => Snapshot != null && Snapshot.Gpus.Count > 0 ? Snapshot.Gpus[0] : null;
        public bool HasWarnings => Snapshot != null && Snapshot.Errors.Count > 0;
        public bool HasNoDrives => Snapshot == null || Snapshot.Drives.Count == 0;
        public string WarningCountText => Snapshot == null ? "" : Snapshot.Errors.Count + " detection warning(s)";

        public string SelectedGameDriveText
        {
            get
            {
                var game = SelectedGame;
                if (game == null || string.IsNullOrEmpty(game.DriveLetter))
                {
                    return "";
                }
                var snapshot = Snapshot;
                if (snapshot != null)
                {
                    foreach (var drive in snapshot.Drives)
                    {
                        if (string.Equals(drive.Letter, game.DriveLetter, StringComparison.OrdinalIgnoreCase))
                        {
                            return "Free on " + drive.Letter + ": " + ByteFormatter.FormatBytes(drive.FreeBytes);
                        }
                    }
                }
                return "";
            }
        }

        public override async void OnNavigatedTo()
        {
            base.OnNavigatedTo();
            SelectedGame = Library.SelectedGame;
            if (Snapshot == null)
            {
                await RefreshAsync();
            }
        }

        private async Task RefreshAsync()
        {
            if (IsRefreshing)
            {
                return;
            }
            IsRefreshing = true;
            StatusText = "Detecting hardware...";
            try
            {
                var snapshot = await SystemState.RefreshAsync();
                if (snapshot != null)
                {
                    LastRefreshText = "Updated " + snapshot.CapturedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
                    StatusText = SnapshotHasRealData(snapshot) ? "System ready" : "Detection incomplete (values shown as Unknown)";
                }
                Raise(nameof(SelectedGameDriveText));
            }
            finally
            {
                IsRefreshing = false;
            }
        }

        private static bool SnapshotHasRealData(HardwareSnapshot snapshot)
        {
            return snapshot.Cpu != null && snapshot.Cpu.Name != null && snapshot.Cpu.Name.HasValue
                || snapshot.Memory != null && snapshot.Memory.TotalBytes != null && snapshot.Memory.TotalBytes.HasValue;
        }
    }
}
