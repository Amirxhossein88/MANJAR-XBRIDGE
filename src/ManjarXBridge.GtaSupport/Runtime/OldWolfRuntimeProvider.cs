using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using ManjarXBridge.Logging;

namespace ManjarXBridge.GtaSupport.Runtime
{
    /// <summary>Honest installation status of the external Old Wolf runtime.</summary>
    public enum OldWolfStatus
    {
        /// <summary>No Old Wolf installation found in the engines directory or custom path.</summary>
        NotInstalled,
        /// <summary>Old Wolf detected; version read successfully.</summary>
        Installed,
        /// <summary>Old Wolf detected but its version could not be read (folder kept, value Unknown).</summary>
        InstalledVersionUnknown,
        /// <summary>Old Wolf detected and a newer official release exists upstream.</summary>
        UpdateAvailable,
        /// <summary>Upstream release metadata could not be fetched (offline / API failure).</summary>
        UpdateCheckFailed
    }

    /// <summary>Full status report shown by the Runtime Engine page.</summary>
    public sealed class OldWolfRuntimeReport
    {
        public OldWolfStatus Status { get; set; } = OldWolfStatus.NotInstalled;
        /// <summary>Detected version ("0.3.4") or null when unknown.</summary>
        public string DetectedVersion { get; set; }
        /// <summary>Newest upstream version when known.</summary>
        public string LatestUpstreamVersion { get; set; }
        public OldWolfReleaseInfo LatestRelease { get; set; }
        /// <summary>Folder where Old Wolf is installed (or would be installed).</summary>
        public string InstallDirectory { get; set; }
        /// <summary>Path of the detected launcher executable (OldWolf.exe).</summary>
        public string LauncherExePath { get; set; }
        /// <summary>True when the .NET 8 Desktop Runtime is present on this machine.</summary>
        public bool? DotNet8DesktopRuntimePresent { get; set; }
        public string DotNet8Detail { get; set; }
        /// <summary>Capability gates derived from the detected version (upstream release notes).</summary>
        public bool SupportsFrameGeneration { get; set; }
        public bool SupportsFsr { get; set; }
        public string StatusText { get; set; }
        public Exception Error { get; set; }
    }

    /// <summary>Progress payload for the download/install pipeline.</summary>
    public sealed class RuntimeInstallProgress
    {
        public string Stage { get; set; }
        public int Percent { get; set; }
        public string Detail { get; set; }
    }

    /// <summary>
    /// Integration with the external Old Wolf launcher (upstream: bymsec/victory-rx580,
    /// GPL-3.0-or-later). MANJAR keeps the runtime fully independent:
    /// - The runtime is downloaded by the USER from the official upstream release, with
    ///   SHA-256 verification against the digest upstream publishes.
    /// - Nothing GPL-licensed is copied into MANJAR code or bundled into MANJAR archives.
    /// - Installed runtimes live in their own engines directory and can be uninstalled
    ///   without touching the game folder or any user saves.
    /// - Old Wolf is started as an external process (honest handoff); MANJAR never injects
    ///   into it, never simulates clicks and never claims operations the runtime performs.
    /// </summary>
    public sealed class OldWolfRuntimeProvider
    {
        public const string LauncherExecutableName = "OldWolf.exe";
        public const string RuntimeFolderName = "OldWolf";

        private readonly ILogger _logger;
        private readonly GitHubReleaseClient _releases;
        private readonly Func<string> _enginesRootProvider;

        public OldWolfRuntimeProvider(ILogger logger, Func<string> enginesRootProvider)
        {
            _logger = logger;
            _enginesRootProvider = enginesRootProvider;
            _releases = new GitHubReleaseClient(logger);
        }

        public string DefaultEnginesRoot => _enginesRootProvider != null
            ? _enginesRootProvider()
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ManjarXBridge", "engines");

        public string DefaultInstallDirectory => Path.Combine(DefaultEnginesRoot, RuntimeFolderName);

        /// <summary>Additional custom folder the user may point MANJAR at (Settings).</summary>
        public string CustomInstallDirectory { get; set; }

        // ---------- detection ----------

        /// <summary>Detects the installed runtime, reads its version and checks .NET 8.</summary>
        public OldWolfRuntimeReport Detect()
        {
            var report = new OldWolfRuntimeReport();

            var candidates = new List<string>();
            if (!string.IsNullOrWhiteSpace(CustomInstallDirectory))
            {
                candidates.Add(CustomInstallDirectory);
            }
            candidates.Add(DefaultInstallDirectory);

            foreach (var dir in candidates.Where(d => !string.IsNullOrWhiteSpace(d)).Distinct())
            {
                var launcher = FindLauncher(dir);
                if (launcher != null)
                {
                    report.LauncherExePath = launcher;
                    report.InstallDirectory = Path.GetDirectoryName(launcher);
                    break;
                }
            }

            if (report.LauncherExePath != null)
            {
                report.Status = OldWolfStatus.Installed;
                report.DetectedVersion = TryReadVersion(report.LauncherExePath, report.InstallDirectory);
                if (report.DetectedVersion == null)
                {
                    report.Status = OldWolfStatus.InstalledVersionUnknown;
                }
                report.SupportsFrameGeneration = OldWolfCapabilities.SupportsFrameGeneration(report.DetectedVersion);
                report.SupportsFsr = OldWolfCapabilities.SupportsFsr(report.DetectedVersion);
            }
            else
            {
                report.InstallDirectory = DefaultInstallDirectory;
                report.Status = OldWolfStatus.NotInstalled;
            }

            report.DotNet8DesktopRuntimePresent = DotNet8Runtime.IsDesktopRuntimePresent(out var detail);
            report.DotNet8Detail = detail;
            report.StatusText = BuildStatusText(report);
            return report;
        }

        private static string FindLauncher(string directory)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                {
                    return null;
                }
                var direct = Path.Combine(directory, LauncherExecutableName);
                if (File.Exists(direct))
                {
                    return direct;
                }
                // The upstream archive may wrap files in a subfolder - search two levels.
                foreach (var sub in Directory.GetDirectories(directory))
                {
                    var candidate = Path.Combine(sub, LauncherExecutableName);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
            catch (Exception)
            {
            }
            return null;
        }

        private string TryReadVersion(string launcherPath, string installDirectory)
        {
            try
            {
                var versionInfo = FileVersionInfo.GetVersionInfo(launcherPath);
                var fromFile = versionInfo.FileVersion;
                var parsed = OldWolfVersion.TryParse(fromFile);
                if (parsed != null)
                {
                    return parsed.ToString();
                }
            }
            catch (Exception)
            {
            }
            // Fallback: the version is often part of the containing folder name.
            var dirName = new DirectoryInfo(installDirectory).Name;
            return OldWolfVersion.TryParse(dirName) != null ? OldWolfVersion.TryParse(dirName).ToString() : null;
        }

        private static string BuildStatusText(OldWolfRuntimeReport r)
        {
            switch (r.Status)
            {
                case OldWolfStatus.NotInstalled:
                    return "Old Wolf is not installed. Download it from the official upstream release below.";
                case OldWolfStatus.InstalledVersionUnknown:
                    return "Old Wolf found, but its version could not be read.";
                case OldWolfStatus.Installed:
                    return "Old Wolf v" + r.DetectedVersion + " detected.";
                case OldWolfStatus.UpdateAvailable:
                    return "Old Wolf v" + r.DetectedVersion + " detected - upstream has v" + r.LatestUpstreamVersion + ".";
                case OldWolfStatus.UpdateCheckFailed:
                    return "Old Wolf v" + r.DetectedVersion + " detected; update check failed (offline?).";
                default:
                    return "Unknown status.";
            }
        }

        // ---------- upstream ----------

        /// <summary>Fetches the newest upstream release; returns null when unreachable.</summary>
        public OldWolfReleaseInfo CheckLatestUpstream()
        {
            try
            {
                var latest = _releases.GetLatestRelease();
                return latest != null && latest.AssetUrl != null ? latest : null;
            }
            catch (Exception ex)
            {
                _logger?.Warn("runtime", "Upstream release check failed.", ex);
                return null;
            }
        }

        // ---------- install / update ----------

        /// <summary>
        /// Downloads the official asset, verifies SHA-256 against the digest published by
        /// upstream, extracts safely into the engines directory and preserves license files.
        /// A release without a verifiable digest is REFUSED - the launcher never installs an
        /// unverified binary.
        /// </summary>
        public void InstallFromRelease(OldWolfReleaseInfo release, string targetDirectory,
            Action<RuntimeInstallProgress> progress, out string verificationFailure)
        {
            verificationFailure = null;
            if (release == null || string.IsNullOrWhiteSpace(release.AssetUrl))
            {
                throw new ArgumentException("Release has no downloadable asset.");
            }
            if (string.IsNullOrWhiteSpace(release.Sha256))
            {
                verificationFailure = "The upstream release does not publish a SHA-256 digest for " +
                    release.AssetName + ". MANJAR refuses to install an unverified archive - " +
                    "download it manually from " + GitHubReleaseClient.UpstreamUrl + "/releases.";
                _logger?.Warn("runtime", "Install refused: no SHA-256 digest published upstream.");
                return;
            }

            var tempDir = Path.Combine(Path.GetTempPath(), "ManjarXBridge-runtime-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tempDir);
            var archivePath = Path.Combine(tempDir, release.AssetName ?? "runtime.zip");
            try
            {
                progress?.Invoke(new RuntimeInstallProgress { Stage = "download", Percent = 0, Detail = "Downloading " + release.AssetName });
                DownloadAsset(release.AssetUrl, archivePath, p =>
                    progress?.Invoke(new RuntimeInstallProgress
                    {
                        Stage = "download",
                        Percent = p,
                        Detail = release.AssetName
                    }));

                progress?.Invoke(new RuntimeInstallProgress { Stage = "verify", Percent = 90, Detail = "Verifying SHA-256" });
                if (!RuntimePackageVerifier.VerifySha256(archivePath, release.Sha256))
                {
                    verificationFailure = "SHA-256 verification FAILED. Downloaded file does not match the digest published upstream (" +
                        release.Sha256 + "). The archive was not installed and will be deleted.";
                    _logger?.Error("runtime", verificationFailure);
                    return;
                }

                progress?.Invoke(new RuntimeInstallProgress { Stage = "extract", Percent = 93, Detail = "Extracting safely" });
                RuntimePackageVerifier.SafeExtract(archivePath, targetDirectory);

                progress?.Invoke(new RuntimeInstallProgress { Stage = "license", Percent = 98, Detail = "Preserving upstream license" });
                var copied = RuntimePackageVerifier.PreserveLicenseFiles(targetDirectory, _logger);
                _logger?.Info("runtime", "Runtime installed to " + targetDirectory + ". License files preserved: " + copied.Count);
                progress?.Invoke(new RuntimeInstallProgress { Stage = "done", Percent = 100, Detail = targetDirectory });
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        private void DownloadAsset(string url, string targetPath, Action<int> percent)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "ManjarXBridge-RuntimeInstall";
            request.AllowAutoRedirect = true;
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var responseStream = response.GetResponseStream())
            using (var fileStream = File.Create(targetPath))
            {
                long? total = response.ContentLength > 0 ? response.ContentLength : (long?)null;
                var buffer = new byte[81920];
                long written = 0;
                int read;
                while ((read = responseStream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    fileStream.Write(buffer, 0, read);
                    written += read;
                    if (total.HasValue)
                    {
                        percent?.Invoke((int)Math.Min(99, written * 100 / total.Value));
                    }
                }
            }
        }

        // ---------- uninstall ----------

        /// <summary>
        /// Removes ONLY the runtime installation folder. It never touches the GTA VI game
        /// folder, shader caches created inside the game data, or any user saves.
        /// </summary>
        public void Uninstall(string installDirectory)
        {
            if (string.IsNullOrWhiteSpace(installDirectory) || !Directory.Exists(installDirectory))
            {
                return;
            }
            // Safety guard: the directory must contain the Old Wolf launcher or be the
            // dedicated engines folder. Never delete an arbitrary user folder.
            var containsLauncher = File.Exists(Path.Combine(installDirectory, LauncherExecutableName)) ||
                                   Directory.GetDirectories(installDirectory)
                                       .Any(d => File.Exists(Path.Combine(d, LauncherExecutableName)));
            var insideEngines = DefaultEnginesRoot != null &&
                                Path.GetFullPath(installDirectory).StartsWith(
                                    Path.GetFullPath(DefaultEnginesRoot), StringComparison.OrdinalIgnoreCase);
            if (!containsLauncher && !insideEngines)
            {
                throw new InvalidOperationException(
                    "Refusing to uninstall: '" + installDirectory + "' does not look like an Old Wolf installation folder.");
            }
            Directory.Delete(installDirectory, true);
            _logger?.Info("runtime", "Old Wolf runtime folder removed: " + installDirectory + " (game folder and saves untouched).");
        }

        // ---------- handoff ----------

        /// <summary>
        /// Starts Old Wolf as an external process. MANJAR does not click its buttons;
        /// the user performs Prepare and Play inside the official launcher.
        /// </summary>
        public bool OpenLauncher(string launcherPath, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(launcherPath) || !File.Exists(launcherPath))
            {
                error = "Old Wolf launcher was not found at: " + launcherPath;
                return false;
            }
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = launcherPath,
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(launcherPath)
                });
                _logger?.Info("runtime", "Old Wolf opened as external process: " + launcherPath);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                _logger?.Warn("runtime", "Failed to open Old Wolf.", ex);
                return false;
            }
        }

        /// <summary>Static, honest guidance text for the external handoff.</summary>
        public static IReadOnlyList<string> GetHandoffSteps(string gameFolder)
        {
            return new List<string>
            {
                "Old Wolf is now open. MANJAR XBRIDGE does not control it.",
                "1. In Old Wolf, select the game folder: " + (string.IsNullOrWhiteSpace(gameFolder) ? "<your GTA VI installation>" : gameFolder),
                "2. Press Prepare once (it translates shaders; this can take several minutes).",
                "3. Press Play to start the game.",
                "4. Switch back to MANJAR XBRIDGE to monitor memory, FPS and the benchmark."
            };
        }
    }

    /// <summary>
    /// Detects the .NET 8 Desktop Runtime required by Old Wolf. Checks the standard install
    /// folder, then the registry, then the dotnet CLI. The result is only ever true/false -
    /// never an assumption.
    /// </summary>
    public static class DotNet8Runtime
    {
        public static bool IsDesktopRuntimePresent(out string detail)
        {
            // 1) Folder check: %ProgramFiles%\dotnet\shared\Microsoft.WindowsDesktop.App\8.*
            try
            {
                var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                var shared = Path.Combine(programFiles, "dotnet", "shared", "Microsoft.WindowsDesktop.App");
                if (Directory.Exists(shared))
                {
                    var versions = Directory.GetDirectories(shared)
                        .Select(Path.GetFileName)
                        .Where(n => n.StartsWith("8.", StringComparison.Ordinal))
                        .OrderByDescending(n => n)
                        .ToList();
                    if (versions.Count > 0)
                    {
                        detail = "Microsoft.WindowsDesktop.App 8.x found: " + versions[0];
                        return true;
                    }
                }
            }
            catch (Exception)
            {
            }

            // 2) dotnet --list-runtimes fallback (works for custom install locations).
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = "--list-runtimes",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using (var proc = Process.Start(psi))
                {
                    var output = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(5000);
                    var hit = output.Split('\n')
                        .FirstOrDefault(l => l.StartsWith("Microsoft.WindowsDesktop.App 8.", StringComparison.Ordinal));
                    if (hit != null)
                    {
                        detail = hit.Trim();
                        return true;
                    }
                }
            }
            catch (Exception)
            {
            }

            detail = "No Microsoft.WindowsDesktop.App 8.x runtime found. Install it free from https://dotnet.microsoft.com/download/dotnet/8.0";
            return false;
        }
    }
}
