using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ManjarXBridge.GtaSupport.GtaGame
{
    /// <summary>Validation verdict for one aspect of the GTA VI installation.</summary>
    public sealed class GameCheckItem
    {
        public string Name { get; set; }
        public bool Passed { get; set; }
        public bool IsKnown { get; set; } = true;
        /// <summary>Mandatory checks (folder + executable) gate launch readiness; informational checks do not.</summary>
        public bool IsMandatory { get; set; }
        public string Detail { get; set; }
    }

    /// <summary>Full install-health report for the user's GTA VI folder.</summary>
    public sealed class GtaGameReport
    {
        public string GameFolder { get; set; }
        public string ExecutablePath { get; set; }
        public bool ExecutableFound { get; set; }
        public long? ExecutableSizeBytes { get; set; }
        /// <summary>Free space on the drive hosting the game, in bytes (null when unknown).</summary>
        public long? GameDriveFreeBytes { get; set; }
        public long? GameDriveTotalBytes { get; set; }
        /// <summary>"SSD", "HDD" or null when the drive type could not be determined.</summary>
        public string GameDriveMediaType { get; set; }
        public List<GameCheckItem> Checks { get; } = new List<GameCheckItem>();
        public bool AllMandatoryChecksPassed => Checks.Where(c => c.IsMandatory && c.IsKnown).All(c => c.Passed);

        /// <summary>
        /// Shader preparation is owned by the Old Wolf launcher. MANJAR never reads or
        /// writes runtime-internal state, so this stays an honest pointer unless the
        /// runtime exposes a documented status file.
        /// </summary>
        public string ShaderPreparationStatus { get; } =
            "Managed by Old Wolf: press Prepare once in the official launcher (first run can take several minutes). MANJAR does not read or modify the runtime's shader state.";

        public string RuntimeCompatibilityNote { get; set; }
    }

    /// <summary>
    /// Validates the user-selected GTA VI installation folder. Read-only: the game folder,
    /// its files and any DRM/authenticity mechanisms are never touched, modified, replaced
    /// or circumvented. MANJAR also never downloads or distributes game files.
    /// </summary>
    public static class GtaGameValidator
    {
        /// <summary>The executable name the upstream runtime requires (Old Wolf selects a folder containing it).</summary>
        public const string GameExecutableName = Configuration.GtaSettings.GameExecutableName;

        public static GtaGameReport Validate(string folder)
        {
            var report = new GtaGameReport { GameFolder = folder };

            var folderKnown = !string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder);
            report.Checks.Add(new GameCheckItem
            {
                Name = "Game folder exists",
                Passed = folderKnown,
                IsKnown = true,
                IsMandatory = true,
                Detail = folderKnown ? folder : (string.IsNullOrWhiteSpace(folder) ? "No folder selected." : "Folder not found: " + folder)
            });

            if (folderKnown)
            {
                var exePath = Path.Combine(folder, GameExecutableName);
                report.ExecutablePath = exePath;
                var exeFound = File.Exists(exePath);
                report.ExecutableFound = exeFound;
                if (exeFound)
                {
                    try
                    {
                        var info = new FileInfo(exePath);
                        report.ExecutableSizeBytes = info.Length;
                    }
                    catch (Exception)
                    {
                    }
                }
                report.Checks.Add(new GameCheckItem
                {
                    Name = GameExecutableName + " present",
                    Passed = exeFound,
                    IsKnown = true,
                    IsMandatory = true,
                    Detail = exeFound ? exePath : "The required executable was not found in the selected folder. Old Wolf expects the Xbox Series version."
                });

                // Drive facts (free space + media type) are informational, not mandatory.
                try
                {
                    var drive = new DriveInfo(Path.GetPathRoot(folder) ?? folder);
                    if (drive.IsReady)
                    {
                        report.GameDriveFreeBytes = drive.AvailableFreeSpace;
                        report.GameDriveTotalBytes = drive.TotalSize;
                    }
                }
                catch (Exception)
                {
                }

                try
                {
                    report.GameDriveMediaType = DriveMediaTypeProbe.TryGetMediaType(Path.GetPathRoot(folder));
                }
                catch (Exception)
                {
                }

                report.Checks.Add(new GameCheckItem
                {
                    Name = "Free space on game drive",
                    Passed = !report.GameDriveFreeBytes.HasValue || report.GameDriveFreeBytes.Value >= 15L * 1024 * 1024 * 1024,
                    IsKnown = report.GameDriveFreeBytes.HasValue,
                    IsMandatory = false,
                    Detail = report.GameDriveFreeBytes.HasValue
                        ? Math.Round(report.GameDriveFreeBytes.Value / 1024.0 / 1024 / 1024, 1) + " GB free" +
                          (report.GameDriveMediaType != null ? " (" + report.GameDriveMediaType + ")" : "") +
                          (report.GameDriveFreeBytes.Value < 15L * 1024 * 1024 * 1024 ? " - low; the runtime builds a multi-GB shader cache" : "")
                        : "Free space could not be read."
                });
            }

            return report;
        }
    }

    /// <summary>
    /// Best-effort media type probe (SSD / HDD). Uses the Windows Storage WMI provider
    /// when available; null means "could not determine" - never a guess.
    /// </summary>
    public static class DriveMediaTypeProbe
    {
        public static string TryGetMediaType(string driveRoot)
        {
            if (string.IsNullOrWhiteSpace(driveRoot))
            {
                return null;
            }
            try
            {
                var letter = driveRoot.TrimEnd('\\', '/').ToUpperInvariant();
                if (letter.Length != 2 || !letter.EndsWith(":", StringComparison.Ordinal))
                {
                    return null;
                }
                using (var searcher = new System.Management.ManagementObjectSearcher(
                    "SELECT DeviceID, MediaType FROM MSFT_PhysicalDisk"))
                using (var partitionQuery = new System.Management.ManagementObjectSearcher(
                    "ASSOCIATORS OF {Win32_LogicalDisk.DeviceID='" + letter + "'} WHERE AssocClass = Win32_LogicalDiskToPartition"))
                {
                    // Map logical disk -> partition -> disk -> media type via disk index.
                    var diskIds = new List<string>();
                    foreach (var partition in partitionQuery.Get())
                    {
                        var deviceId = Convert.ToString(partition["DeviceID"]);
                        if (!string.IsNullOrEmpty(deviceId))
                        {
                            diskIds.Add(deviceId);
                        }
                    }
                    if (diskIds.Count == 0)
                    {
                        return null;
                    }
                    foreach (var disk in searcher.Get())
                    {
                        var deviceId = Convert.ToString(disk["DeviceID"]);
                        var mediaType = Convert.ToInt32(disk["MediaType"]);
                        if (diskIds.Any(id => id.EndsWith(deviceId ?? "", StringComparison.OrdinalIgnoreCase)))
                        {
                            switch (mediaType)
                            {
                                case 3: return "HDD";
                                case 4: return "SSD";
                                default: return null;
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            return null;
        }
    }
}
