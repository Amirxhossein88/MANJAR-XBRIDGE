using ManjarXBridge.Logging;

namespace ManjarXBridge.Configuration
{
    /// <summary>
    /// Forward-compatible migration hook. v0.1 uses settings version 1; future versions
    /// add ordered, versioned transformations here instead of losing user data.
    /// </summary>
    public static class SettingsMigrator
    {
        public const int CurrentVersion = 1;

        public static AppSettings Migrate(AppSettings settings, ILogger logger)
        {
            if (settings == null)
            {
                return DefaultSettingsFactory.Create();
            }
            if (settings.SettingsVersion > CurrentVersion)
            {
                logger?.Warn("config", "Settings file was written by a newer version; loading with best effort.");
            }
            // v1 -> v1: nothing to migrate yet.
            settings.SettingsVersion = CurrentVersion;
            return settings;
        }
    }
}
