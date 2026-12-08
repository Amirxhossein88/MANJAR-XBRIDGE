using System;
using System.IO;
using System.Windows;
using ManjarXBridge.App.Services;
using ManjarXBridge.App.Models;
using ManjarXBridge.App.ViewModels;
using ManjarXBridge.Compatibility;
using ManjarXBridge.Configuration;
using ManjarXBridge.Core.Hardware;
using ManjarXBridge.Core.Launcher;
using ManjarXBridge.GameLauncher;
using ManjarXBridge.Hardware;
using ManjarXBridge.Logging;

namespace ManjarXBridge.App.Bootstrap
{
    /// <summary>
    /// Composition root. Wires every service once, in dependency order,
    /// without any external DI container.
    /// </summary>
    public static class ServiceHub
    {
        public static Logger Log { get; private set; }
        public static SettingsStore Settings { get; private set; }
        public static IHardwareDetectionService Hardware { get; private set; }
        public static ISystemMetricsService Metrics { get; private set; }
        public static IGameLaunchService Launcher { get; private set; }
        public static GameLibraryService Library { get; private set; }
        public static CompatibilityRegistry Compatibility { get; private set; }
        public static SystemStateService SystemState { get; private set; }
        public static LiveTickService LiveTick { get; private set; }
        public static NavigationService Navigation { get; private set; }
        public static IDialogService Dialogs { get; private set; }
        public static ThemeService Themes { get; private set; }

        public static string Version => "0.1.0";
        public static string Slogan => "Your Hardware. Your Games. No Limits.";

        public static void Init()
        {
            Settings = new SettingsStore(null);
            Log = Logger.Create(Settings.DataRoot);
            Settings = new SettingsStore(Log);
            Log.Info("app", $"MANJAR XBRIDGE v{Version} starting. Data root: {Settings.DataRoot}");

            Settings.Load();

            Hardware = new WmiHardwareDetectionService(Log);
            Metrics = new SystemMetricsService(Log);
            Launcher = new ProcessLaunchService(Log);
            Library = new GameLibraryService(Settings, Log, () => Settings.IconsDirectory);
            Compatibility = new CompatibilityRegistry(
                Log,
                new EngineLocator(() => Settings.Current.Compatibility.EnginesRootPath,
                                  Path.Combine(Settings.DataRoot, "engines")));
            SystemState = new SystemStateService(Hardware, Metrics, Log);
            LiveTick = new LiveTickService(Metrics, Launcher, () => Library.SelectedGame);
            Themes = new ThemeService();
            Dialogs = new DialogService();
            Navigation = new NavigationService(CreateViewModel);

            Log.Info("app", "Service hub initialized.");
        }

        private static ViewModelBase CreateViewModel(PageKind kind)
        {
            switch (kind)
            {
                case PageKind.Dashboard: return new DashboardViewModel();
                case PageKind.Library: return new LibraryViewModel();
                case PageKind.SystemInfo: return new SystemInfoViewModel();
                case PageKind.Performance: return new PerformanceViewModel();
                case PageKind.Compatibility: return new CompatibilityViewModel();
                case PageKind.Settings: return new SettingsViewModel();
                case PageKind.Logs: return new LogsViewModel();
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        public static void Shutdown()
        {
            try { LiveTick?.Stop(); } catch { }
            try { Settings?.Save(Settings.Current); } catch { }
            Log?.Info("app", "MANJAR XBRIDGE shutting down.");
            Log?.Dispose();
        }
    }
}
