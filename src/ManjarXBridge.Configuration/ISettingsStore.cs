namespace ManjarXBridge.Configuration
{
    public interface ISettingsStore
    {
        /// <summary>The last loaded or saved settings object (always non-null).</summary>
        AppSettings Current { get; }

        string DataRoot { get; }
        string SettingsFilePath { get; }
        string BackupsDirectory { get; }

        AppSettings Load();
        void Save(AppSettings settings);

        /// <summary>Manually creates a timestamped backup of the current settings file.</summary>
        string BackupNow();

        /// <summary>Restores the newest backup if one exists. Returns true on success.</summary>
        bool RestoreLatestBackup();

        /// <summary>Raised after Save so listeners can react.</summary>
        event System.Action Saved;
    }
}
