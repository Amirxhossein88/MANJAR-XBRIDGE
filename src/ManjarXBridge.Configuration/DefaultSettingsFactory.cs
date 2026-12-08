namespace ManjarXBridge.Configuration
{
    public static class DefaultSettingsFactory
    {
        public static AppSettings Create()
        {
            return new AppSettings
            {
                SettingsVersion = SettingsMigrator.CurrentVersion,
                AppVersionAtLastSave = "0.1.0"
            };
        }
    }
}
