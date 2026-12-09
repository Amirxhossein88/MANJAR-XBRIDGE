using System;
using System.IO;
using System.Windows;
using ManjarXBridge.App.Services;
using ManjarXBridge.App.Models;
using ManjarXBridge.App.ViewModels;
using ManjarXBridge.Benchmark;
using ManjarXBridge.Compatibility;
using ManjarXBridge.Configuration;
using ManjarXBridge.Core.Hardware;
using ManjarXBridge.Core.Launcher;
using ManjarXBridge.GameLauncher;
using ManjarXBridge.GtaSupport.Gpu;
using ManjarXBridge.GtaSupport.GtaGame;
using ManjarXBridge.GtaSupport.Memory;
using ManjarXBridge.GtaSupport.Runtime;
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

        // v0.2.0: dedicated GTA VI services.
        public static OldWolfRuntimeProvider OldWolf { get; private set; }
        public static GtaInstallationService GtaInstallation { get; private set; }
        public static MemoryStatusService MemoryStatus { get; private set; }
        public static BenchmarkEngine Benchmark { get; private set; }
        public static BenchmarkStore BenchmarkStore { get; private set; }

        // v0.3.0: console experience services.
        public static AudioService Audio { get; private set; }
        public static ControllerService Controller { get; private set; }

        public static string Version => "0.3.0";
        public static string Slogan => "Your Hardware. Your Game. Your World.";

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

            Func<string> enginesRoot = () => !string.IsNullOrWhiteSpace(Settings.Current.Compatibility.EnginesRootPath)
                ? Settings.Current.Compatibility.EnginesRootPath
                : Path.Combine(Settings.DataRoot, "engines");

            OldWolf = new OldWolfRuntimeProvider(Log, enginesRoot)
            {
                CustomInstallDirectory = string.IsNullOrWhiteSpace(Settings.Current.Gta.RuntimeInstallPath)
                    ? null
                    : Settings.Current.Gta.RuntimeInstallPath
            };
            GtaInstallation = new GtaInstallationService(Settings, Log);
            MemoryStatus = new MemoryStatusService(Log, () => Settings.DataRoot);

            Benchmark = new BenchmarkEngine(Log, Metrics);
            BenchmarkStore = new BenchmarkStore(() => Path.Combine(Settings.DataRoot, "benchmarks"));

            SystemState = new SystemStateService(Hardware, Metrics, Log);
            LiveTick = new LiveTickService(Metrics, Launcher, () => Library.SelectedGame);
            Themes = new ThemeService();
            Dialogs = new DialogService();
            Navigation = new NavigationService(CreateViewModel);

            // v0.3.0: console experience - original sound set + controller input.
            Audio = new AudioService(Log);
            Audio.UpdateSettings(Settings.Current.Audio);
            Controller = new ControllerService(Log);

            // Per-game monitoring follows the dedicated GTA VI configuration.
            Metrics.SetGameProcessName(GtaSettings.GameExecutableName.Replace(".exe", ""));

            Log.Info("app", "Service hub initialized.");
        }

        private static ViewModelBase CreateViewModel(PageKind kind)
        {
            switch (kind)
            {
                case PageKind.Dashboard: return new DashboardViewModel();
                case PageKind.GtaSetup: return new GtaSetupViewModel();
                case PageKind.Runtime: return new RuntimeViewModel();
                case PageKind.Performance: return new PerformanceViewModel();
                case PageKind.Graphics: return new GraphicsViewModel();
                case PageKind.Logs: return new LogsViewModel();
                case PageKind.Settings: return new SettingsViewModel();
                // Legacy pages still available (kept for v0.1 compatibility).
                case PageKind.Library: return new LibraryViewModel();
                case PageKind.SystemInfo: return new SystemInfoViewModel();
                case PageKind.Compatibility: return new CompatibilityViewModel();
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        public static void Shutdown()
        {
            try { Benchmark?.Cancel(); } catch { }
            try { Controller?.Dispose(); } catch { }
            try { Audio?.Shutdown(); } catch { }
            try { LiveTick?.Stop(); } catch { }
            try { Settings?.Save(Settings.Current); } catch { }
            Log?.Info("app", "MANJAR XBRIDGE shutting down.");
            Log?.Dispose();
        }
    }
}
