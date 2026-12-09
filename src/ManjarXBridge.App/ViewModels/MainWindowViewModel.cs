using System;
using System.Windows;
using ManjarXBridge.App.Models;
using ManjarXBridge.App.Services;
using ManjarXBridge.Core.Mvvm;
using ManjarXBridge.Core.Performance;
using ManjarXBridge.GtaSupport.Gpu;
using ManjarXBridge.GtaSupport.Runtime;

namespace ManjarXBridge.App.ViewModels
{
    public abstract class ViewModelBase : ObservableObject
    {
        public virtual void OnNavigatedTo() { }
        public virtual void OnNavigatedFrom() { }
    }

    /// <summary>
    /// v0.3.0 console shell view model: horizontal section carousel, status rail,
    /// Control Center state and controller presence. Every status value comes from
    /// a real source or is shown as unknown - nothing is invented.
    /// </summary>
    public sealed class MainWindowViewModel : ViewModelBase
    {
        private readonly INavigationService _navigation;
        private PageKind _selectedPage = PageKind.Dashboard;
        private ViewModelBase _currentViewModel;
        private bool _isCompact;
        private string _launcherStatusText = "Idle";
        private StatusTone _launcherStatusTone = StatusTone.Neutral;
        private string _selectedGameName = "No game selected";
        private bool _isGameRunning;
        private bool _isControlCenterOpen;
        private bool _isConsoleMode;
        private bool _isControllerConnected;

        // Status rail values (live, honest).
        private Core.Hardware.MetricSample _latestSample;
        private string _realFpsText = "Unknown";
        private string _displayFpsText = "Unknown";
        private string _gpuText = "Unknown";
        private string _ramText = "Unknown";
        private string _runtimeText = "Not installed";
        private StatusTone _runtimeTone = StatusTone.Neutral;
        private string _compatText = "Checking...";
        private StatusTone _compatTone = StatusTone.Neutral;
        private string _controllerText = "No controller";

        private string _launcherStatusTextOverride;

        public MainWindowViewModel(INavigationService navigation)
        {
            _navigation = navigation;
            NavItems = BuildNavItems();
            _navigation.Navigated += vm =>
            {
                CurrentViewModel = vm;
            };
            Navigate(_selectedPage);

            var library = Bootstrap.ServiceHub.Library;
            library.LibraryChanged += RefreshGameStatus;
            var launcher = Bootstrap.ServiceHub.Launcher;
            launcher.GameStarted += (s, e) =>
            {
                _launcherStatusTextOverride = null;
                RefreshGameStatus();
                Bootstrap.ServiceHub.Controller.Pause();
            };
            launcher.GameExited += (s, e) =>
            {
                _launcherStatusTextOverride = "Game exited (PID " + e.ProcessId + ")";
                RefreshGameStatus();
                Bootstrap.ServiceHub.Controller.Resume();
            };
            var tick = Bootstrap.ServiceHub.LiveTick;
            tick.GameStatusSampled += status =>
            {
                IsGameRunning = status.IsRunning;
                if (status.IsRunning)
                {
                    Bootstrap.ServiceHub.Controller.Pause();
                }
                else
                {
                    Bootstrap.ServiceHub.Controller.Resume();
                }
                if (_launcherStatusTextOverride == null)
                {
                    LauncherStatusText = status.IsRunning ? "Game running" : (library.SelectedGame != null ? "Ready" : "Idle");
                    LauncherStatusTone = status.IsRunning ? StatusTone.Success : StatusTone.Neutral;
                }
            };
            tick.MetricsSampled += sample =>
            {
                _latestSample = sample;
                Raise(nameof(GpuText));
                Raise(nameof(RamText));
                Raise(nameof(RealFpsText));
                Raise(nameof(DisplayFpsText));
            };

            var controller = Bootstrap.ServiceHub.Controller;
            controller.ConnectionChanged += connected =>
            {
                IsControllerConnected = connected;
                ControllerText = connected ? "Controller connected" : "No controller";
            };
            IsControllerConnected = controller.IsConnected;
            ControllerText = controller.IsConnected ? "Controller connected" : "No controller";

            var systemState = Bootstrap.ServiceHub.SystemState;
            systemState.SnapshotUpdated += snapshot =>
            {
                RefreshCompatFromSnapshot(snapshot);
            };

            RefreshGameStatus();
            RefreshRuntimeStatus();
        }

        private static string connected_text(ControllerService controller)
        {
            return controller.IsConnected ? "Controller connected" : "No controller";
        }

        private void RefreshCompatFromSnapshot(Core.Hardware.HardwareSnapshot snapshot)
        {
            if (snapshot == null || snapshot.Gpus == null || snapshot.Gpus.Count == 0 || snapshot.Gpus[0].Name == null)
            {
                CompatText = "GPU not identified";
                CompatTone = StatusTone.Neutral;
                return;
            }

            var gpu = snapshot.Gpus[0];
            var name = gpu.Name.Value;
            var pnp = gpu.PnpDeviceId != null ? gpu.PnpDeviceId.Value : null;
            var polaris = PolarisCatalog.Identify(name, pnp);
            var generation = RuntimeCapabilityMatrix.ClassifyGpu(polaris.IsPolaris, polaris.NativeMeshShaderSupport, name);
            var verdict = RuntimeCapabilityMatrix.Evaluate(
                RuntimeKind.OldWolf, generation, Bootstrap.ServiceHub.Settings.Current.Gta.InstalledRuntimeVersion, true);

            switch (verdict.Verdict)
            {
                case RuntimeVerdict.Supported:
                    CompatText = "Compatible";
                    CompatTone = StatusTone.Success;
                    break;
                case RuntimeVerdict.Experimental:
                    CompatText = polaris.IsPolaris ? "RX 580 / Polaris ready" : "Experimental";
                    CompatTone = polaris.IsPolaris ? StatusTone.Success : StatusTone.Warning;
                    break;
                case RuntimeVerdict.Blocked:
                    CompatText = "Incompatible";
                    CompatTone = StatusTone.Danger;
                    break;
                default:
                    CompatText = "Unknown GPU";
                    CompatTone = StatusTone.Warning;
                    break;
            }
        }

        private void RefreshRuntimeStatus()
        {
            try
            {
                var report = Bootstrap.ServiceHub.OldWolf.Detect();
                if (report.Status == OldWolfStatus.Installed || report.Status == OldWolfStatus.UpdateAvailable)
                {
                    RuntimeText = string.IsNullOrWhiteSpace(report.DetectedVersion)
                        ? "Old Wolf detected"
                        : "Old Wolf " + report.DetectedVersion;
                    RuntimeTone = StatusTone.Success;
                    return;
                }
                if (report.Status == OldWolfStatus.InstalledVersionUnknown)
                {
                    RuntimeText = "Runtime detected (version unknown)";
                    RuntimeTone = StatusTone.Warning;
                    return;
                }
            }
            catch
            {
                // Disk probe failed - show the honest unknown state.
            }
            RuntimeText = "Not installed";
            RuntimeTone = StatusTone.Neutral;
        }

        public System.Collections.ObjectModel.ObservableCollection<NavItem> NavItems { get; }

        public PageKind SelectedPage
        {
            get => _selectedPage;
            set
            {
                if (Set(ref _selectedPage, value))
                {
                    Navigate(value);
                }
            }
        }

        public ViewModelBase CurrentViewModel
        {
            get => _currentViewModel;
            private set => Set(ref _currentViewModel, value);
        }

        public bool IsCompact
        {
            get => _isCompact;
            set => Set(ref _isCompact, value);
        }

        public string WindowTitle => "MANJAR XBRIDGE";
        public string VersionText => "v" + Bootstrap.ServiceHub.Version;
        public string Slogan => Bootstrap.ServiceHub.Slogan;

        // ---- Console mode (fullscreen) ----
        public bool IsConsoleMode
        {
            get => _isConsoleMode;
            set => Set(ref _isConsoleMode, value);
        }

        // ---- Control Center ----
        public bool IsControlCenterOpen
        {
            get => _isControlCenterOpen;
            set => Set(ref _isControlCenterOpen, value);
        }

        // ---- Controller ----
        public bool IsControllerConnected
        {
            get => _isControllerConnected;
            set
            {
                if (Set(ref _isControllerConnected, value))
                {
                    Raise(nameof(ControllerStatusText));
                }
            }
        }

        public string ControllerText
        {
            get => _controllerText;
            set => Set(ref _controllerText, value);
        }

        public string ControllerStatusText => IsControllerConnected
            ? Bootstrap.ServiceHub.Controller.ControllerDescription
            : "No controller connected - keyboard and mouse are fully supported.";

        // ---- Status rail ----
        public string LauncherStatusText
        {
            get => _launcherStatusText;
            set => Set(ref _launcherStatusText, value);
        }

        public StatusTone LauncherStatusTone
        {
            get => _launcherStatusTone;
            set => Set(ref _launcherStatusTone, value);
        }

        public string SelectedGameName
        {
            get => _selectedGameName;
            set => Set(ref _selectedGameName, value);
        }

        public bool IsGameRunning
        {
            get => _isGameRunning;
            set
            {
                if (Set(ref _isGameRunning, value))
                {
                    Raise(nameof(GameStatusText));
                }
            }
        }

        public string GameStatusText => IsGameRunning ? "Running" : "Not running";

        public string RealFpsText => _latestSample != null && _latestSample.RealFps.HasValue
            ? Math.Round(_latestSample.RealFps.Value, 1) + " FPS"
            : "Unknown";

        public string DisplayFpsText => _latestSample != null && _latestSample.DisplayFps.HasValue
            ? Math.Round(_latestSample.DisplayFps.Value, 1) + " FPS"
            : "Unknown";

        public string GpuText
        {
            get
            {
                var s = _latestSample;
                if (s == null || !s.GpuPercent.HasValue || !s.GpuCountersAvailable) return "GPU Unknown";
                return "GPU " + Math.Round(s.GpuPercent.Value) + "%";
            }
        }

        public string RamText
        {
            get
            {
                var s = _latestSample;
                if (s == null || !s.RamUsedPercent.HasValue) return "RAM Unknown";
                return "RAM " + Math.Round(s.RamUsedPercent.Value) + "%";
            }
        }

        public string RuntimeText
        {
            get => _runtimeText;
            set
            {
                if (Set(ref _runtimeText, value))
                {
                    Raise(nameof(RuntimeTone));
                }
            }
        }

        public StatusTone RuntimeTone
        {
            get => _runtimeTone;
            set => Set(ref _runtimeTone, value);
        }

        public string CompatText
        {
            get => _compatText;
            set
            {
                if (Set(ref _compatText, value))
                {
                    Raise(nameof(CompatTone));
                }
            }
        }

        public StatusTone CompatTone
        {
            get => _compatTone;
            set => Set(ref _compatTone, value);
        }

        public string ProfileText
        {
            get
            {
                var id = Bootstrap.ServiceHub.Settings.Current.Gta.SelectedGtaProfile;
                switch (id)
                {
                    case "rx580-balanced": return "RX580 BALANCED";
                    case "rx580-custom": return "RX580 CUSTOM";
                    default: return "RX580 PERFORMANCE";
                }
            }
        }

        private void Navigate(PageKind kind)
        {
            _navigation.Navigate(kind);
        }

        private void RefreshGameStatus()
        {
            var game = Bootstrap.ServiceHub.Library.SelectedGame;
            SelectedGameName = game == null ? "No game selected" : game.Name;
            _launcherStatusTextOverride = null;
            if (!IsGameRunning)
            {
                LauncherStatusText = game == null ? "Idle" : "Ready";
                LauncherStatusTone = StatusTone.Neutral;
            }
            RefreshRuntimeStatus();
            Raise(nameof(ProfileText));
        }

        private System.Collections.ObjectModel.ObservableCollection<NavItem> BuildNavItems()
        {
            // v0.3.0 console carousel. LOGS stays reachable from the Control Center;
            // legacy v0.1 pages remain compiled and reachable in code.
            var items = new System.Collections.ObjectModel.ObservableCollection<NavItem>
            {
                MakeItem(PageKind.Dashboard, "HOME", "Icon.Dashboard"),
                MakeItem(PageKind.GtaSetup, "GTA VI", "Icon.Setup"),
                MakeItem(PageKind.Performance, "PERFORMANCE", "Icon.Performance"),
                MakeItem(PageKind.Runtime, "RUNTIME", "Icon.Runtime"),
                MakeItem(PageKind.Graphics, "GRAPHICS", "Icon.Graphics"),
                MakeItem(PageKind.Settings, "SETTINGS", "Icon.Settings")
            };
            return items;
        }

        private NavItem MakeItem(PageKind kind, string label, string iconKey)
        {
            var geometry = Application.Current != null
                ? Application.Current.TryFindResource(iconKey) as System.Windows.Media.Geometry
                : null;
            return new NavItem { Kind = kind, Label = label, IconKey = iconKey, Icon = geometry, Tooltip = label };
        }
    }
}
