using ManjarXBridge.Logging;

namespace ManjarXBridge.Configuration
{
    /// <summary>
    /// Forward-compatible migration hook. v0.2 uses settings version 2; future versions
    /// add ordered, versioned transformations here instead of losing user data.
    /// </summary>
    public static class SettingsMigrator
    {
        public const int CurrentVersion = 2;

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

            // v1 -> v2 (MANJAR XBRIDGE 0.1.x -> 0.2.0): GTA VI sections did not exist.
            // Newtonsoft keeps them at their C# defaults because the properties are
            // initialized inline; validate and repair defensively.
            if (settings.Gta == null)
            {
                settings.Gta = new GtaSettings();
            }
            if (settings.Benchmark == null)
            {
                settings.Benchmark = new BenchmarkSettings();
            }

            settings.SettingsVersion = CurrentVersion;
            return settings;
        }
    }
}
