using System;
using System.Windows;
using ManjarXBridge.App.Models;
using ManjarXBridge.App.Services;
using ManjarXBridge.Core.Mvvm;
using ManjarXBridge.Core.Performance;

namespace ManjarXBridge.App.ViewModels
{
    public abstract class ViewModelBase : ObservableObject
    {
        public virtual void OnNavigatedTo() { }
        public virtual void OnNavigatedFrom() { }
    }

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
            launcher.GameStarted += (s, e) => { _launcherStatusTextOverride = null; RefreshGameStatus(); };
            launcher.GameExited += (s, e) =>
            {
                _launcherStatusTextOverride = "Game exited (PID " + e.ProcessId + ")";
                RefreshGameStatus();
            };
            var tick = Bootstrap.ServiceHub.LiveTick;
            tick.GameStatusSampled += status =>
            {
                IsGameRunning = status.IsRunning;
                if (_launcherStatusTextOverride == null)
                {
                    LauncherStatusText = status.IsRunning ? "Game running" : (library.SelectedGame != null ? "Ready" : "Idle");
                    LauncherStatusTone = status.IsRunning ? StatusTone.Success : StatusTone.Neutral;
                }
            };
            RefreshGameStatus();
        }

        private string _launcherStatusTextOverride;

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
        }

        private System.Collections.ObjectModel.ObservableCollection<NavItem> BuildNavItems()
        {
            // v0.2.0: dedicated GTA VI navigation. Legacy pages (Library, System Info,
            // Compatibility) remain compiled and reachable in code but are intentionally
            // not part of the main navigation anymore.
            var items = new System.Collections.ObjectModel.ObservableCollection<NavItem>
            {
                MakeItem(PageKind.Dashboard, "Dashboard", "Icon.Dashboard"),
                MakeItem(PageKind.GtaSetup, "GTA VI Setup", "Icon.Setup"),
                MakeItem(PageKind.Runtime, "Runtime Engine", "Icon.Runtime"),
                MakeItem(PageKind.Performance, "Performance", "Icon.Performance"),
                MakeItem(PageKind.Graphics, "Graphics Settings", "Icon.Graphics"),
                MakeItem(PageKind.Logs, "Logs", "Icon.Logs"),
                MakeItem(PageKind.Settings, "Settings", "Icon.Settings")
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
