using System;
using System.Collections.ObjectModel;
using System.Linq;
using ManjarXBridge.App.Bootstrap;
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

    public sealed class PerformanceViewModel : ViewModelBase
    {
        private MetricSample _sample;
        private GameProcessStatus _runningStatus;
        private Core.Games.GameEntry _selectedGame;
        private ObservableCollection<ProfileOptionViewModel> _profiles;
        private PerformanceProfileKind _selectedProfile;
        private string _saveStateText = "";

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

            ServiceHub.LiveTick.MetricsSampled += sample => Sample = sample;
            ServiceHub.LiveTick.GameStatusSampled += status => RunningStatus = status;
            ServiceHub.Library.LibraryChanged += () => SelectedGame = ServiceHub.Library.SelectedGame;
        }

        public RelayCommand SelectProfileCommand { get; }
        public RelayCommand SaveProfileCommand { get; }

        public MetricSample Sample
        {
            get => _sample;
            private set => Set(ref _sample, value);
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

        public Core.Games.GameEntry SelectedGame
        {
            get => _selectedGame;
            private set => Set(ref _selectedGame, value);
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

        public string GpuNote
        {
            get
            {
                if (Sample == null || !Sample.GpuCountersAvailable)
                {
                    return "GPU utilization is not available: the Windows \"GPU Engine\" performance counters were not found on this system. The launcher will not invent a value.";
                }
                return "GPU utilization aggregated from Windows GPU Engine performance counters (approximate, capped at 100%).";
            }
        }

        public string RunningProcessText
        {
            get
            {
                if (RunningStatus == null || !RunningStatus.IsRunning)
                {
                    return SelectedGame == null
                        ? "No game selected."
                        : SelectedGame.Name + " is not running.";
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

        public string RamDetailText
        {
            get
            {
                var sample = Sample;
                if (sample == null || !sample.RamUsedBytes.HasValue || !sample.RamTotalBytes.HasValue)
                {
                    return "Unknown";
                }
                return ByteFormatter.FormatBytes(sample.RamUsedBytes.Value) + " / " + ByteFormatter.FormatBytes(sample.RamTotalBytes.Value);
            }
        }

        public string VramDetailText
        {
            get
            {
                var sample = Sample;
                if (sample == null || !sample.VramCountersAvailable)
                {
                    return "VRAM usage reporting needs the Windows \"GPU Adapter Memory\" counters; they were not found.";
                }
                if (!sample.VramUsedBytes.HasValue)
                {
                    return "No dedicated VRAM usage reported right now.";
                }
                return ByteFormatter.FormatBytes(sample.VramUsedBytes.Value) + " dedicated (total size not exposed by these counters).";
            }
        }

        public override void OnNavigatedTo()
        {
            base.OnNavigatedTo();
            SelectedGame = ServiceHub.Library.SelectedGame;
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
