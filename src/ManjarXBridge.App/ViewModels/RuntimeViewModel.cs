using System;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.App.Models;
using ManjarXBridge.Core.Mvvm;
using ManjarXBridge.GtaSupport.Gpu;
using ManjarXBridge.GtaSupport.Runtime;

namespace ManjarXBridge.App.ViewModels
{
    /// <summary>Runtime Engine page: Old Wolf detection, official install/update, uninstall, handoff.</summary>
    public sealed class RuntimeViewModel : ViewModelBase
    {
        private OldWolfRuntimeReport _report;
        private string _statusLine = "";
        private string _installHint = "";
        private int _installPercent;
        private bool _isBusy;
        private string _latestUpstreamText = "Not checked";
        private string _handoffText = "";

        public RuntimeViewModel()
        {
            DetectCommand = new RelayCommand(RefreshReport);
            CheckUpdateCommand = new RelayCommand(CheckUpdate);
            InstallCommand = new AsyncRelayCommand(() => InstallLatestAsync());
            UninstallCommand = new RelayCommand(Uninstall);
            OpenLauncherCommand = new RelayCommand(OpenLauncher);
        }

        public RelayCommand DetectCommand { get; }
        public RelayCommand CheckUpdateCommand { get; }
        public AsyncRelayCommand InstallCommand { get; }
        public RelayCommand UninstallCommand { get; }
        public RelayCommand OpenLauncherCommand { get; }

        public OldWolfRuntimeReport Report
        {
            get => _report;
            private set
            {
                if (Set(ref _report, value))
                {
                    Raise(nameof(InstalledVersionText));
                    Raise(nameof(DotNetText));
                    Raise(nameof(FrameGenSupportText));
                    Raise(nameof(FsrSupportText));
                    Raise(nameof(InstallDirectoryText));
                    Raise(nameof(IsInstalled));
                    Raise(nameof(CanInstall));
                }
            }
        }

        public string StatusLine
        {
            get => _statusLine;
            private set => Set(ref _statusLine, value);
        }

        public string InstallHint
        {
            get => _installHint;
            private set => Set(ref _installHint, value);
        }

        public int InstallPercent
        {
            get => _installPercent;
            private set => Set(ref _installPercent, value);
        }

        public bool IsBusy
        {
            get => _isBusy;
            private set => Set(ref _isBusy, value);
        }

        public string LatestUpstreamText
        {
            get => _latestUpstreamText;
            private set => Set(ref _latestUpstreamText, value);
        }

        public string HandoffText
        {
            get => _handoffText;
            private set => Set(ref _handoffText, value);
        }

        public string InstalledVersionText => Report == null || Report.Status == OldWolfStatus.NotInstalled
            ? "Not installed"
            : "Old Wolf v" + (Report.DetectedVersion ?? "unknown version");

        public string DotNetText => Report == null
            ? ""
            : Report.DotNet8DesktopRuntimePresent switch
            {
                true => "OK - .NET 8 Desktop Runtime detected" + (string.IsNullOrWhiteSpace(Report.DotNet8Detail) ? "" : " (" + Report.DotNet8Detail + ")"),
                false => "MISSING - Old Wolf needs the .NET 8 Desktop Runtime (free from Microsoft).",
                null => ".NET 8 Desktop Runtime could not be checked."
            };

        public string FrameGenSupportText => Report == null || !Report.SupportsFrameGeneration
            ? "Frame generation: not available with this runtime version (needs Old Wolf v0.3.1 or newer)."
            : "Frame generation: available (Off / 2x / 3x, documented since Old Wolf v0.3.1).";

        public string FsrSupportText => Report == null || !Report.SupportsFsr
            ? "FSR upscaling: not offered by this runtime version."
            : "FSR upscaling: documented by the upstream README (much slower on RX 580 than Title 2/3).";

        public string InstallDirectoryText => Report?.InstallDirectory ?? "";

        public bool IsInstalled => Report != null &&
            (Report.Status == OldWolfStatus.Installed ||
             Report.Status == OldWolfStatus.InstalledVersionUnknown ||
             Report.Status == OldWolfStatus.UpdateAvailable);

        public bool CanInstall => !IsBusy;

        // ---------- v0.3.0: genuine runtime capability selection ----------

        private RuntimeCapabilityResult _oldWolfCapability;
        private RuntimeCapabilityResult _larpCapability;

        /// <summary>Verdict for the installed/selected Old Wolf runtime on this hardware.</summary>
        public RuntimeCapabilityResult OldWolfCapability
        {
            get => _oldWolfCapability;
            private set
            {
                if (Set(ref _oldWolfCapability, value))
                {
                    Raise(nameof(OldWolfCapabilityTone));
                }
            }
        }

        /// <summary>Verdict for LARP on this hardware - documented as incompatible on Polaris.</summary>
        public RuntimeCapabilityResult LarpCapability
        {
            get => _larpCapability;
            private set
            {
                if (Set(ref _larpCapability, value))
                {
                    Raise(nameof(LarpCapabilityTone));
                }
            }
        }

        public StatusTone OldWolfCapabilityTone => ToneFor(OldWolfCapability);
        public StatusTone LarpCapabilityTone => ToneFor(LarpCapability);

        private static StatusTone ToneFor(RuntimeCapabilityResult result)
        {
            if (result == null) return StatusTone.Neutral;
            switch (result.Verdict)
            {
                case RuntimeVerdict.Supported: return StatusTone.Success;
                case RuntimeVerdict.Experimental: return StatusTone.Warning;
                case RuntimeVerdict.Blocked: return StatusTone.Danger;
                default: return StatusTone.Neutral;
            }
        }

        private void RecomputeCapabilities()
        {
            var snapshot = ServiceHub.SystemState.LatestSnapshot;
            var name = snapshot != null && snapshot.Gpus != null && snapshot.Gpus.Count > 0 && snapshot.Gpus[0].Name != null
                ? snapshot.Gpus[0].Name.Value
                : null;
            var pnp = snapshot != null && snapshot.Gpus != null && snapshot.Gpus.Count > 0 && snapshot.Gpus[0].PnpDeviceId != null
                ? snapshot.Gpus[0].PnpDeviceId.Value
                : null;

            var polaris = PolarisCatalog.Identify(name, pnp);
            var generation = RuntimeCapabilityMatrix.ClassifyGpu(polaris.IsPolaris, polaris.NativeMeshShaderSupport, name);
            var version = Report != null ? Report.DetectedVersion : ServiceHub.Settings.Current.Gta.InstalledRuntimeVersion;

            OldWolfCapability = RuntimeCapabilityMatrix.Evaluate(RuntimeKind.OldWolf, generation, version, true);
            LarpCapability = RuntimeCapabilityMatrix.Evaluate(RuntimeKind.Larp, generation, null, true);
        }

        public override void OnNavigatedTo()
        {
            base.OnNavigatedTo();
            RefreshReport();
        }

        private void RefreshReport()
        {
            try
            {
                Report = ServiceHub.OldWolf.Detect();
                StatusLine = Report.StatusText;
                if (IsInstalled)
                {
                    ServiceHub.Settings.Current.Gta.InstalledRuntimeVersion = Report.DetectedVersion ?? "";
                    ServiceHub.Settings.Current.Gta.RuntimeInstallPath = Report.InstallDirectory ?? "";
                    ServiceHub.Settings.Save(ServiceHub.Settings.Current);
                }
            }
            catch (Exception ex)
            {
                StatusLine = "Detection failed: " + ex.Message;
                ServiceHub.Log.Warn("runtime", "Old Wolf detection failed.", ex);
            }
            RecomputeCapabilities();
        }

        private void CheckUpdate()
        {
            LatestUpstreamText = "Checking...";
            var release = ServiceHub.OldWolf.CheckLatestUpstream();
            if (release == null)
            {
                LatestUpstreamText = "Upstream could not be reached (offline or GitHub unavailable).";
                return;
            }
            LatestUpstreamText = "Latest upstream release: " + release.Tag +
                                 (release.IsPrerelease ? " (pre-release)" : "") +
                                 " - asset " + release.AssetName +
                                 (release.Sha256 != null ? " [SHA-256 published: " + release.Sha256.Substring(0, 12) + "...]" : " [no digest published]");
            if (Report != null && Report.DetectedVersion != null && release.Tag != null)
            {
                Report.LatestUpstreamVersion = release.Tag.TrimStart('v');
                Report.LatestRelease = release;
                Report.Status = OldWolfVersion.IsNewerThan(release.Tag, Report.DetectedVersion)
                    ? OldWolfStatus.UpdateAvailable
                    : Report.Status;
                Report.StatusText = Report.Status == OldWolfStatus.UpdateAvailable
                    ? "Old Wolf v" + Report.DetectedVersion + " detected - upstream has v" + release.Tag.TrimStart('v') + "."
                    : Report.StatusText;
                Raise(nameof(InstalledVersionText));
                StatusLine = Report.StatusText;
            }
        }

        private async System.Threading.Tasks.Task InstallLatestAsync()
        {
            IsBusy = true;
            InstallHint = "Fetching official release metadata...";
            InstallPercent = 0;
            try
            {
                var release = ServiceHub.OldWolf.CheckLatestUpstream();
                if (release == null)
                {
                    InstallHint = "Could not reach the official upstream repository. Open the releases page in a browser to download manually.";
                    return;
                }

                LatestUpstreamText = "Installing " + release.Tag + " from the official upstream asset " + release.AssetName;

                var target = ServiceHub.OldWolf.DefaultInstallDirectory;
                var result = await System.Threading.Tasks.Task.Run(() =>
                {
                    ServiceHub.OldWolf.InstallFromRelease(release, target,
                        p => System.Windows.Application.Current?.Dispatcher?.Invoke(() =>
                        {
                            InstallPercent = p.Percent;
                            InstallHint = p.Stage switch
                            {
                                "download" => "Downloading official archive... " + p.Percent + "%",
                                "verify" => "Verifying SHA-256 against the digest published upstream...",
                                "extract" => "Extracting safely...",
                                "license" => "Preserving upstream license files...",
                                "done" => "Installed to " + p.Detail,
                                _ => p.Detail
                            };
                        }),
                        out var verificationFailure);
                    return verificationFailure;
                }).ConfigureAwait(true);

                if (!string.IsNullOrEmpty(result))
                {
                    InstallHint = result;
                    ServiceHub.Dialogs.Alert("Verification failed", result);
                    return;
                }

                InstallHint = "Installed and SHA-256 verified. Upstream license files were preserved in the licenses folder.";
                RefreshReport();
            }
            catch (Exception ex)
            {
                InstallHint = "Installation failed: " + ex.Message;
                ServiceHub.Log.Error("runtime", "Install failed.", ex);
            }
            finally
            {
                IsBusy = false;
                Raise(nameof(CanInstall));
            }
        }

        private void Uninstall()
        {
            if (!IsInstalled || Report?.InstallDirectory == null)
            {
                return;
            }
            var ok = ServiceHub.Dialogs.Confirm("Uninstall Old Wolf",
                "Remove the Old Wolf runtime folder?\n\n'" + Report.InstallDirectory + "'\n\n" +
                "Your GTA VI game folder, shader caches inside the game data and all saves are NOT touched. " +
                "MANJAR only deletes the runtime installation folder.",
                "Uninstall", true);
            if (!ok)
            {
                return;
            }
            try
            {
                ServiceHub.OldWolf.Uninstall(Report.InstallDirectory);
                ServiceHub.Settings.Current.Gta.InstalledRuntimeVersion = "";
                ServiceHub.Settings.Save(ServiceHub.Settings.Current);
                InstallHint = "Runtime folder removed. Game files and saves were not touched.";
            }
            catch (Exception ex)
            {
                ServiceHub.Dialogs.Alert("Uninstall failed", ex.Message);
            }
            RefreshReport();
        }

        private void OpenLauncher()
        {
            if (Report == null || Report.LauncherExePath == null)
            {
                ServiceHub.Dialogs.Alert("Not installed", "Install Old Wolf first (Runtime Engine page).");
                return;
            }
            if (ServiceHub.OldWolf.OpenLauncher(Report.LauncherExePath, out var error))
            {
                HandoffText = string.Join("\n", OldWolfRuntimeProvider.GetHandoffSteps(ServiceHub.Settings.Current.Gta.GameFolder));
            }
            else
            {
                ServiceHub.Dialogs.Alert("Could not open Old Wolf", error);
            }
        }
    }
}
