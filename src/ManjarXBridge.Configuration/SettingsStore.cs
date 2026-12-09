using System;
using System.IO;
using System.Linq;
using ManjarXBridge.Logging;
using Newtonsoft.Json;

namespace ManjarXBridge.Configuration
{
    /// <summary>
    /// JSON settings persistence under %LocalAppData%\ManjarXBridge.
    /// - Atomic saves (temp file + replace).
    /// - Automatic timestamped backups before every modification.
    /// - Graceful recovery from corrupted JSON files.
    /// </summary>
    public sealed class SettingsStore : ISettingsStore
    {
        private readonly ILogger _logger;
        private readonly string _dataRoot;
        private const int MaxBackups = 10;

        public event Action Saved;

        public SettingsStore(ILogger logger, string dataRootOverride = null)
        {
            _logger = logger;
            _dataRoot = string.IsNullOrWhiteSpace(dataRootOverride)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ManjarXBridge")
                : dataRootOverride;
        }

        public AppSettings Current { get; private set; } = DefaultSettingsFactory.Create();

        public string DataRoot => _dataRoot;
        public string SettingsFilePath => Path.Combine(_dataRoot, "config", "settings.json");
        public string BackupsDirectory => Path.Combine(_dataRoot, "config", "backups");

        public string LogsDirectory => Path.Combine(_dataRoot, "logs");
        public string IconsDirectory => Path.Combine(_dataRoot, "icons");

        public AppSettings Load()
        {
            EnsureDirectories();
            try
            {
                if (!File.Exists(SettingsFilePath))
                {
                    _logger?.Info("config", "No settings file found; using defaults. Path: " + SettingsFilePath);
                    Current = DefaultSettingsFactory.Create();
                    return Current;
                }

                var json = File.ReadAllText(SettingsFilePath);
                var settings = JsonConvert.DeserializeObject<AppSettings>(json, JsonSerializerFactory.Create());
                if (settings == null)
                {
                    throw new JsonException("Deserialized settings were null.");
                }
                if (settings.Games == null)
                {
                    settings.Games = new System.Collections.Generic.List<ManjarXBridge.Core.Games.GameEntry>();
                }
                Current = SettingsMigrator.Migrate(settings, _logger);
                _logger?.Info("config", $"Settings loaded ({Current.Games.Count} games, theme '{Current.Theme?.WindowTheme}').");
                return Current;
            }
            catch (JsonException ex)
            {
                _logger?.Error("config", "Settings JSON is corrupted; recovering with defaults.", ex);
                QuarantineCorruptedFile();
                Current = DefaultSettingsFactory.Create();
                return Current;
            }
            catch (Exception ex)
            {
                _logger?.Error("config", "Unexpected error loading settings; using defaults.", ex);
                Current = DefaultSettingsFactory.Create();
                return Current;
            }
        }

        public void Save(AppSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }
            EnsureDirectories();
            try
            {
                settings.AppVersionAtLastSave = "0.2.0";
                settings.SettingsVersion = SettingsMigrator.CurrentVersion;

                // Automatic backup before modifying the existing file.
                if (File.Exists(SettingsFilePath))
                {
                    BackupNow();
                }

                var json = JsonConvert.SerializeObject(settings, JsonSerializerFactory.Create());
                var tempPath = SettingsFilePath + ".tmp";
                File.WriteAllText(tempPath, json);

                if (File.Exists(SettingsFilePath))
                {
                    File.Replace(tempPath, SettingsFilePath, null);
                }
                else
                {
                    File.Move(tempPath, SettingsFilePath);
                }

                Current = settings;
                _logger?.Info("config", "Settings saved.");
                Saved?.Invoke();
            }
            catch (Exception ex)
            {
                _logger?.Error("config", "Failed to save settings.", ex);
                throw;
            }
        }

        public string BackupNow()
        {
            try
            {
                if (!File.Exists(SettingsFilePath))
                {
                    return null;
                }
                Directory.CreateDirectory(BackupsDirectory);
                var name = "settings-backup-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".json";
                var target = Path.Combine(BackupsDirectory, name);
                File.Copy(SettingsFilePath, target, true);
                PruneBackups();
                return target;
            }
            catch (Exception ex)
            {
                _logger?.Warn("config", "Backup failed.", ex);
                return null;
            }
        }

        public bool RestoreLatestBackup()
        {
            try
            {
                if (!Directory.Exists(BackupsDirectory))
                {
                    return false;
                }
                var newest = new DirectoryInfo(BackupsDirectory)
                    .GetFiles("settings-backup-*.json")
                    .OrderByDescending(f => f.Name)
                    .FirstOrDefault();
                if (newest == null)
                {
                    return false;
                }

                // Validate the backup parses before replacing the live file.
                var json = File.ReadAllText(newest.FullName);
                JsonConvert.DeserializeObject<AppSettings>(json, JsonSerializerFactory.Create());

                File.Copy(newest.FullName, SettingsFilePath, true);
                _logger?.Info("config", "Restored settings from backup: " + newest.Name);
                Current = Load();
                return true;
            }
            catch (Exception ex)
            {
                _logger?.Error("config", "Restore failed.", ex);
                return false;
            }
        }

        public void ResetToDefaults()
        {
            var defaults = DefaultSettingsFactory.Create();
            Save(defaults);
        }

        private void QuarantineCorruptedFile()
        {
            try
            {
                if (!File.Exists(SettingsFilePath))
                {
                    return;
                }
                var quarantine = Path.Combine(
                    Path.GetDirectoryName(SettingsFilePath),
                    "settings.corrupt-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".json");
                File.Copy(SettingsFilePath, quarantine, true);
                File.Delete(SettingsFilePath);
                _logger?.Warn("config", "Corrupted settings preserved at: " + quarantine);
            }
            catch (Exception ex)
            {
                _logger?.Warn("config", "Could not quarantine corrupted settings file.", ex);
            }
        }

        private void PruneBackups()
        {
            try
            {
                var dir = new DirectoryInfo(BackupsDirectory);
                var backups = dir.GetFiles("settings-backup-*.json")
                    .OrderByDescending(f => f.Name)
                    .ToList();
                for (int i = MaxBackups; i < backups.Count; i++)
                {
                    backups[i].Delete();
                }
            }
            catch
            {
            }
        }

        private void EnsureDirectories()
        {
            Directory.CreateDirectory(_dataRoot);
            Directory.CreateDirectory(Path.Combine(_dataRoot, "config"));
        }
    }
}
