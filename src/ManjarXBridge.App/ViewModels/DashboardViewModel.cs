using System;
using System.Linq;
using System.Threading.Tasks;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.App.Services;
using ManjarXBridge.Core.Helpers;
using ManjarXBridge.Core.Hardware;
using ManjarXBridge.Core.Launcher;
using ManjarXBridge.Core.Mvvm;
using ManjarXBridge.GtaSupport.Gpu;
using ManjarXBridge.GtaSupport.GtaGame;
using ManjarXBridge.GtaSupport.Memory;
using ManjarXBridge.GtaSupport.Runtime;

namespace ManjarXBridge.App.ViewModels
{
    public sealed class DashboardViewModel : ViewModelBase
    {
        private HardwareSnapshot _snapshot;
        private bool _isRefreshing;
        private string _lastRefreshText = "Not refreshed yet";
        private string _statusText = "Ready";
        private MetricSample _sample;
        private OldWolfRuntimeReport _runtimeReport;
        private GtaGameReport _gameReport;
        private PolarisInfo _polarisInfo;
        private bool _isLaunching;

        public DashboardViewModel()
        {
            RefreshCommand = new AsyncRelayCommand(() => RefreshAsync());

            LaunchCommand = new RelayCommand(() => LaunchGta(), () => !_isLaunching);

            SystemState.SnapshotUpdated += snap =>
            {
                Snapshot = snap;
                StatusText = "System ready";
                RecomputeCompatibility();
            };
            LiveTick.MetricsSampled += sample => Sample = sample;
            ServiceHub.MemoryStatus.Updated += () => Raise(nameof(MemoryHealth));
        }

        private static SystemStateService SystemState => ServiceHub.SystemState;
        private static LiveTickService LiveTick => ServiceHub.LiveTick;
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
                    Raise(nameof(GpuNameText));
                    Raise(nameof(CpuNameText));
                    Raise(nameof(VramText));
                    Raise(nameof(DriverText));
                    Raise(nameof(RamTotalText));
                    Raise(nameof(OsText));
                    Raise(nameof(HasWarnings));
                    Raise(nameof(WarningCountText));
                    Raise(nameof(CapturedText));
                }
            }
        }

        public MetricSample Sample
        {
            get => _sample;
            private set
            {
                if (Set(ref _sample, value))
                {
                    Raise(nameof(RamAvailableText));
                    Raise(nameof(CommitText));
                    Raise(nameof(RealFpsText));
                    Raise(nameof(DisplayFpsText));
                    Raise(nameof(GpuUtilText));
                    Raise(nameof(VramUsedText));
                    Raise(nameof(LiveCpuText));
                    Raise(nameof(LiveRamText));
                }
            }
        }

        public OldWolfRuntimeReport RuntimeReport
        {
            get => _runtimeReport;
            private set
            {
                if (Set(ref _runtimeReport, value))
                {
                    Raise(nameof(RuntimeStatusText));
                    Raise(nameof(RuntimeVersionText));
                    Raise(nameof(LaunchReadinessText));
                }
            }
        }

        public GtaGameReport GameReport
        {
            get => _gameReport;
            private set
            {
                if (Set(ref _gameReport, value))
                {
                    Raise(nameof(GameStatusText));
                    Raise(nameof(GameFolderText));
                    Raise(nameof(LaunchReadinessText));
                }
            }
        }

        public PolarisInfo PolarisInfo
        {
            get => _polarisInfo;
            private set
            {
                if (Set(ref _polarisInfo, value))
                {
                    Raise(nameof(CompatibilityStatusText));
                    Raise(nameof(LaunchReadinessText));
                }
            }
        }

        // ---------- v0.3.0 console home (hero) ----------

        private System.Windows.Media.ImageSource _heroBackground;

        /// <summary>Cinematic hero background: user-selected artwork or the built-in MANJAR nebula.</summary>
        public System.Windows.Media.ImageSource HeroBackground
        {
            get
            {
                if (_heroBackground != null) return _heroBackground;

                var path = ServiceHub.Settings.Current.Experience.HeroBackgroundPath;
                if (!string.IsNullOrWhiteSpace(path) && System.IO.File.Exists(path))
                {
                    try
                    {
                        var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                        bitmap.BeginInit();
                        bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                        bitmap.UriSource = new Uri(path, UriKind.Absolute);
                        bitmap.EndInit();
                        bitmap.Freeze();
                        _heroBackground = bitmap;
                        return _heroBackground;
                    }
                    catch
                    {
                        // Fall through to the built-in artwork.
                    }
                }

                try
                {
                    var uri = new Uri("pack://application:,,,/Assets/hero-default.png", UriKind.Absolute);
                    var bitmap = new System.Windows.Media.Imaging.BitmapImage(uri);
                    bitmap.Freeze();
                    _heroBackground = bitmap;
                }
                catch
                {
                    _heroBackground = null;
                }
                return _heroBackground;
            }
        }

        /// <summary>True when the hero uses a user-selected image (an info caption adapts).</summary>
        public bool HasCustomHero => !string.IsNullOrWhiteSpace(ServiceHub.Settings.Current.Experience.HeroBackgroundPath);

        /// <summary>Last saved benchmark summary for the hero panel. Never fabricated.</summary>
        public string LastBenchmarkText
        {
            get
            {
                try
                {
                    var results = ServiceHub.BenchmarkStore.LoadAll();
                    if (results == null || results.Count == 0)
                    {
                        return "No benchmark run yet - open PERFORMANCE to measure real frame times.";
                    }
                    ManjarXBridge.Benchmark.BenchmarkResult last = results[0];
                    foreach (var r in results)
                    {
                        if (r.StartedUtc > last.StartedUtc) last = r;
                    }
                    var fps = last.FrameCaptureAvailable && last.RealFrames != null && last.RealFrames.AverageFps.HasValue
                        ? Math.Round(last.RealFrames.AverageFps.Value, 1) + " real FPS"
                        : "system metrics only";
                    return last.ProfileDisplayName + " (" + last.StartedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm") + "): " + fps;
                }
                catch
                {
                    return "No benchmark run yet - open PERFORMANCE to measure real frame times.";
                }
            }
        }

        /// <summary>Visual memory health (Healthy / Caution / Critical) from real kernel facts.</summary>
        public MemoryHealthVerdict MemoryHealth
        {
            get
            {
                try
                {
                    return MemoryHealthIndicator.Evaluate(ServiceHub.MemoryStatus.Latest);
                }
                catch
                {
                    return new MemoryHealthVerdict { Level = MemoryHealthLevel.Caution, Title = "Memory unknown" };
                }
            }
        }

        // ---------- display values ----------

        public string GpuNameText => Snapshot != null && Snapshot.Gpus.Count > 0
            ? Snapshot.Gpus[0].Name.Display
            : "Unknown";
        public string CpuNameText => Snapshot?.Cpu?.Name?.Display ?? "Unknown";
        public string VramText => Snapshot != null && Snapshot.Gpus.Count > 0
            ? Snapshot.Gpus[0].VramBytes.Display
            : "Unknown";
        public string DriverText => Snapshot != null && Snapshot.Gpus.Count > 0
            ? Snapshot.Gpus[0].DriverVersion.Display
            : "Unknown";
        public string OsText => Snapshot?.Os?.Edition?.Display ?? "Unknown";

        public string RamTotalText => Snapshot?.Memory?.TotalBytes?.Display ?? "Unknown";

        public string RamAvailableText
        {
            get
            {
                var sample = Sample;
                if (sample != null && sample.RamAvailableBytes.HasValue)
                {
                    return ByteFormatter.FormatBytes(sample.RamAvailableBytes.Value);
                }
                if (Snapshot?.Memory?.AvailableBytes != null && Snapshot.Memory.AvailableBytes.HasValue)
                {
                    return ByteFormatter.FormatBytes(Snapshot.Memory.AvailableBytes.Value);
                }
                return "Unknown";
            }
        }

        public string CommitText
        {
            get
            {
                var sample = Sample;
                if (sample == null || !sample.CommitBytes.HasValue || !sample.CommitLimitBytes.HasValue)
                {
                    return "Unknown";
                }
                return ByteFormatter.FormatBytes(sample.CommitBytes.Value) + " / " +
                       ByteFormatter.FormatBytes(sample.CommitLimitBytes.Value) + " limit";
            }
        }

        public string GpuUtilText => Sample?.GpuPercent.HasValue == true
            ? Math.Round(Sample.GpuPercent.Value) + "%"
            : "Not available";

        public string VramUsedText
        {
            get
            {
                var sample = Sample;
                if (sample == null || !sample.VramCountersAvailable || !sample.VramUsedBytes.HasValue)
                {
                    return "Not available";
                }
                return ByteFormatter.FormatBytes(sample.VramUsedBytes.Value);
            }
        }

        /// <summary>REAL rendered FPS - frames the game actually rendered. Never mixed with display FPS.</summary>
        public string RealFpsText => Sample?.RealFps.HasValue == true
            ? Math.Round(Sample.RealFps.Value, 1) + " FPS"
            : "Not measured";

        /// <summary>DISPLAY FPS - frames presented after frame generation. Separate metric.</summary>
        public string DisplayFpsText => Sample?.DisplayFps.HasValue == true
            ? Math.Round(Sample.DisplayFps.Value, 1) + " FPS"
            : "Not measured";

        public string LiveCpuText => Sample?.CpuPercent.HasValue == true ? Math.Round(Sample.CpuPercent.Value) + "% CPU" : "CPU N/A";
        public string LiveRamText => Sample?.RamUsedPercent.HasValue == true ? Math.Round(Sample.RamUsedPercent.Value) + "% RAM" : "RAM N/A";

        public string RuntimeStatusText
        {
            get
            {
                var report = RuntimeReport;
                if (report == null)
                {
                    return "Checking...";
                }
                switch (report.Status)
                {
                    case OldWolfStatus.Installed:
                        return "Old Wolf v" + report.DetectedVersion;
                    case OldWolfStatus.UpdateAvailable:
                        return "Old Wolf v" + report.DetectedVersion + " (v" + report.LatestUpstreamVersion + " available)";
                    case OldWolfStatus.InstalledVersionUnknown:
                        return "Old Wolf installed (version unknown)";
                    case OldWolfStatus.NotInstalled:
                        return "Not installed";
                    default:
                        return "Update check failed";
                }
            }
        }

        public string RuntimeVersionText => RuntimeReport?.DotNet8DesktopRuntimePresent switch
        {
            true => ".NET 8 Desktop Runtime: present",
            false => ".NET 8 Desktop Runtime: MISSING - install it from Microsoft (free)",
            null => ".NET 8 Desktop Runtime: unknown"
        };

        public string GameStatusText
        {
            get
            {
                var report = GameReport;
                if (report == null)
                {
                    return "Not validated";
                }
                if (string.IsNullOrWhiteSpace(report.GameFolder))
                {
                    return "No folder selected";
                }
                return report.ExecutableFound
                    ? "game_scarlett_master.exe detected"
                    : "Executable not found";
            }
        }

        public string GameFolderText => string.IsNullOrWhiteSpace(GameReport?.GameFolder)
            ? "Set your installation folder in GTA VI Setup"
            : GameReport.GameFolder;

        public string CompatibilityStatusText
        {
            get
            {
                var info = PolarisInfo;
                if (info == null)
                {
                    return "Not checked";
                }
                if (info.IsPolaris)
                {
                    return info.Family + " - supported target";
                }
                return "Not a recognized Polaris GPU";
            }
        }

        public string ProfileText => "Profile: " + ServiceHub.Settings.Current.Gta.SelectedGtaProfile.Replace("rx580-", "").ToUpperInvariant();

        /// <summary>Plain-language launch readiness built only from real checks.</summary>
        public string LaunchReadinessText
        {
            get
            {
                var issues = 0;
                if (RuntimeReport == null || RuntimeReport.Status == OldWolfStatus.NotInstalled) issues++;
                if (RuntimeReport != null && RuntimeReport.DotNet8DesktopRuntimePresent == false) issues++;
                if (GameReport == null || !GameReport.ExecutableFound) issues++;
                return issues == 0
                    ? "All checks passed - ready to launch via Old Wolf"
                    : issues + " item(s) need attention before launch";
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

        public string CapturedText => Snapshot == null
            ? "-"
            : Snapshot.CapturedUtc.ToLocalTime().ToString("HH:mm:ss");

        public bool HasWarnings => Snapshot != null && Snapshot.Errors.Count > 0;
        public string WarningCountText => Snapshot == null ? "" : Snapshot.Errors.Count + " detection warning(s)";

        // ---------- actions ----------

        public override async void OnNavigatedTo()
        {
            base.OnNavigatedTo();
            Raise(nameof(LastBenchmarkText));
            Raise(nameof(MemoryHealth));
            Raise(nameof(HeroBackground));
            Raise(nameof(HasCustomHero));
            RefreshRuntimeStatus();
            RefreshGameStatus();
            if (Snapshot == null)
            {
                await RefreshAsync();
            }
        }

        private void RefreshRuntimeStatus()
        {
            try
            {
                RuntimeReport = ServiceHub.OldWolf.Detect();
            }
            catch (Exception ex)
            {
                ServiceHub.Log.Warn("dashboard", "Runtime detection failed.", ex);
            }
        }

        private void RefreshGameStatus()
        {
            try
            {
                GameReport = ServiceHub.GtaInstallation.Validate();
            }
            catch (Exception ex)
            {
                ServiceHub.Log.Warn("dashboard", "GTA VI validation failed.", ex);
            }
        }

        private void RecomputeCompatibility()
        {
            var snapshot = Snapshot;
            var primary = snapshot != null && snapshot.Gpus.Count > 0 ? snapshot.Gpus[0] : null;
            if (primary != null)
            {
                PolarisInfo = PolarisCatalog.Identify(
                    primary.Name.HasValue ? primary.Name.Value : null,
                    primary.PnpDeviceId != null && primary.PnpDeviceId.HasValue ? primary.PnpDeviceId.Value : null);
            }
        }

        private async Task RefreshAsync()
        {
            if (_isRefreshing)
            {
                return;
            }
            _isRefreshing = true;
            StatusText = "Detecting hardware...";
            try
            {
                var snapshot = await SystemState.RefreshAsync();
                if (snapshot != null)
                {
                    LastRefreshText = "Updated " + snapshot.CapturedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
                    StatusText = SnapshotHasRealData(snapshot) ? "System ready" : "Detection incomplete (values shown as Unknown)";
                }
                ServiceHub.MemoryStatus.Refresh();
                RefreshRuntimeStatus();
                RefreshGameStatus();
                RecomputeCompatibility();
                Raise(nameof(ProfileText));
            }
            finally
            {
                _isRefreshing = false;
            }
        }

        /// <summary>
        /// Honest external handoff: checks readiness, warns about memory when needed, opens
        /// Old Wolf and shows the Prepare/Play guidance. MANJAR never clicks inside Old Wolf.
        /// </summary>
        private void LaunchGta()
        {
            // Refresh everything right before launch so the warnings are current.
            ServiceHub.MemoryStatus.Refresh();
            RefreshRuntimeStatus();
            RefreshGameStatus();

            var report = RuntimeReport;
            if (report == null || report.Status == OldWolfStatus.NotInstalled)
            {
                Dialogs.Alert("Runtime not installed",
                    "Old Wolf is not installed. Open the Runtime Engine page and install it from the official upstream release first.");
                return;
            }
            if (report.DotNet8DesktopRuntimePresent == false)
            {
                Dialogs.Alert(".NET 8 Desktop Runtime missing",
                    "Old Wolf needs the .NET 8 Desktop Runtime. It is free from Microsoft: https://dotnet.microsoft.com/download/dotnet/8.0\n\n" +
                    (report.DotNet8Detail ?? ""));
                return;
            }
            if (GameReport == null || !GameReport.ExecutableFound)
            {
                Dialogs.Alert("Game not detected",
                    "MANJAR could not find game_scarlett_master.exe in the configured folder. Open GTA VI Setup and select your authorized installation folder.");
                return;
            }

            // Memory advisory (16 GB systems). Warn, offer to continue - never block silently,
            // never kill anything, never touch the page file.
            if (ServiceHub.Settings.Current.Gta.WarnOnLowMemoryBeforeLaunch)
            {
                var findings = MemoryAdvisor.Evaluate(ServiceHub.MemoryStatus.ReadFresh());
                if (MemoryAdvisor.HasDanger(findings))
                {
                    var dangers = string.Join("\n\n", findings
                        .Where(f => f.Level == MemoryFinding.LevelDanger)
                        .Select(f => "- " + f.Title + ": " + f.Detail));
                    var proceed = ServiceHub.Dialogs.Confirm("Memory warning",
                        "The memory advisor found blocking problems:\n\n" + dangers +
                        "\n\nYou can still try to launch. Continue?",
                        "Launch anyway", true);
                    if (!proceed)
                    {
                        return;
                    }
                }
            }

            if (ServiceHub.OldWolf.OpenLauncher(report.LauncherExePath, out var error))
            {
                _isLaunching = false;
                Raise(nameof(LaunchReadinessText));
                ServiceHub.Log.Info("launch", "GTA VI handoff: Old Wolf opened.");
                Dialogs.Alert("Old Wolf opened",
                    string.Join("\n", OldWolfRuntimeProvider.GetHandoffSteps(GameReport.GameFolder)));
            }
            else
            {
                Dialogs.Alert("Could not open Old Wolf", error);
            }
        }

        private static bool SnapshotHasRealData(HardwareSnapshot snapshot)
        {
            return snapshot.Cpu != null && snapshot.Cpu.Name != null && snapshot.Cpu.Name.HasValue
                || snapshot.Memory != null && snapshot.Memory.TotalBytes != null && snapshot.Memory.TotalBytes.HasValue;
        }
    }
}
