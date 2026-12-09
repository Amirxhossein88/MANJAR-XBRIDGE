using System;
using System.Collections.Generic;
using System.Linq;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.Configuration;
using ManjarXBridge.GtaSupport.Gpu;
using ManjarXBridge.GtaSupport.GtaGame;
using ManjarXBridge.GtaSupport.Memory;
using ManjarXBridge.Logging;

namespace ManjarXBridge.App.Services
{
    /// <summary>
    /// Bridges the dedicated GTA VI configuration with the validation logic:
    /// persists the selected folder, revalidates on demand and enriches the report
    /// with the Polaris compatibility verdict. Read-only toward the game.
    /// </summary>
    public sealed class GtaInstallationService
    {
        private readonly ISettingsStore _store;
        private readonly ILogger _logger;

        public GtaInstallationService(ISettingsStore store, ILogger logger)
        {
            _store = store;
            _logger = logger;
        }

        public event Action ReportInvalidated;

        public string GameFolder => _store.Current.Gta.GameFolder;

        public void SetGameFolder(string folder)
        {
            _store.Current.Gta.GameFolder = folder ?? "";
            Save();
            _logger?.Info("gta", "GTA VI installation folder set to: " + (string.IsNullOrWhiteSpace(folder) ? "<none>" : folder));
            ReportInvalidated?.Invoke();
        }

        public GtaGameReport Validate()
        {
            var report = GtaGameValidator.Validate(_store.Current.Gta.GameFolder);

            // Enrich with the GPU compatibility verdict from the last hardware snapshot.
            var snapshot = ServiceHub.SystemState != null ? ServiceHub.SystemState.LatestSnapshot : null;
            var primary = snapshot != null && snapshot.Gpus.Count > 0 ? snapshot.Gpus[0] : null;
            if (primary != null)
            {
                var polaris = PolarisCatalog.Identify(
                    primary.Name.HasValue ? primary.Name.Value : null,
                    primary.PnpDeviceId != null && primary.PnpDeviceId.HasValue ? primary.PnpDeviceId.Value : null);
                report.RuntimeCompatibilityNote = polaris.IsPolaris
                    ? polaris.Family + " recognized as " + polaris.Architecture + ". Native mesh shaders: NO (" + polaris.CapabilitySource + ")."
                    : "Primary GPU (" + primary.Name.Display + ") is not a recognized Polaris part: " + polaris.MatchReason + ". The rx580 runtime is built and tested for Polaris; other GPUs are untested territory.";
            }
            else
            {
                report.RuntimeCompatibilityNote = "GPU not detected yet - run a system refresh on the Dashboard.";
            }
            return report;
        }

        private void Save()
        {
            try
            {
                _store.Save(_store.Current);
            }
            catch (Exception ex)
            {
                _logger?.Error("gta", "Failed to persist GTA VI settings.", ex);
            }
        }
    }

    /// <summary>
    /// Periodic memory status for the low-memory advisor: kernel memory status, page file
    /// facts and system drive space. Pure monitoring - it never changes anything.
    /// </summary>
    public sealed class MemoryStatusService
    {
        private readonly ILogger _logger;
        private readonly Func<string> _dataRootProvider;
        private MemoryFacts _latest;

        public MemoryStatusService(ILogger logger, Func<string> dataRootProvider)
        {
            _logger = logger;
            _dataRootProvider = dataRootProvider;
            Refresh();
        }

        public MemoryFacts Latest => _latest;

        public event Action Updated;

        public void Refresh()
        {
            try
            {
                var facts = new MemoryFacts
                {
                    KernelStatus = Core.Helpers.NativeMemoryStatus.Read(),
                    PageFiles = ReadPageFiles(),
                    SystemDriveFreeBytes = ReadSystemDriveFree()
                };
                _latest = facts;
                Updated?.Invoke();
            }
            catch (Exception ex)
            {
                _logger?.Warn("memory", "Memory status refresh failed.", ex);
            }
        }

        /// <summary>Live kernel snapshot for launch-time warnings (always fresh).</summary>
        public MemoryFacts ReadFresh()
        {
            Refresh();
            return _latest;
        }

        private List<PageFileInfo> ReadPageFiles()
        {
            var list = new List<PageFileInfo>();
            try
            {
                bool automaticManaged = false;
                using (var cs = new System.Management.ManagementObjectSearcher(
                    "SELECT AutomaticManagedPagefile FROM Win32_ComputerSystem"))
                {
                    foreach (var row in cs.Get())
                    {
                        automaticManaged = Convert.ToBoolean(row["AutomaticManagedPagefile"]);
                        break;
                    }
                }

                using (var searcher = new System.Management.ManagementObjectSearcher(
                    "SELECT Name, AllocatedBaseSize, CurrentUsage, PeakUsage FROM Win32_PageFileUsage"))
                {
                    foreach (var row in searcher.Get())
                    {
                        list.Add(new PageFileInfo
                        {
                            Path = Convert.ToString(row["Name"]),
                            CurrentSizeMb = ToLong(row["AllocatedBaseSize"]),
                            PeakUsageMb = ToLong(row["PeakUsage"]),
                            SystemManaged = automaticManaged
                        });
                    }
                }
                if (list.Count == 0 && automaticManaged)
                {
                    // System-managed page files may not expose Win32_PageFileUsage rows until used.
                    list.Add(new PageFileInfo
                    {
                        Path = "<system-managed>",
                        CurrentSizeMb = 0,
                        PeakUsageMb = 0,
                        SystemManaged = true
                    });
                }
            }
            catch (Exception ex)
            {
                _logger?.Debug("memory", "Page file enumeration failed: " + ex.Message);
            }
            return list;
        }

        private static long ToLong(object raw)
        {
            try
            {
                return Convert.ToInt64(raw);
            }
            catch
            {
                return 0;
            }
        }

        private long? ReadSystemDriveFree()
        {
            try
            {
                var root = System.IO.Path.GetPathRoot(Environment.SystemDirectory);
                var drive = new System.IO.DriveInfo(root ?? "C:\\");
                if (drive.IsReady)
                {
                    return drive.AvailableFreeSpace;
                }
            }
            catch (Exception)
            {
            }
            return null;
        }
    }
}
