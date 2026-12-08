namespace ManjarXBridge.Compatibility
{
    /// <summary>UI-friendly projection of a provider.</summary>
    public sealed class ProviderDescriptor
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Category { get; set; }
        public string Description { get; set; }
        public ProviderStatus Status { get; set; }
        public string StatusText
        {
            get
            {
                switch (Status)
                {
                    case ProviderStatus.Available: return "Available";
                    case ProviderStatus.NotInstalled: return "Not Installed";
                    case ProviderStatus.UnsupportedHardware: return "Unsupported Hardware";
                    default: return "Not Implemented";
                }
            }
        }
        public string StatusDetail { get; set; }
        public string PlannedTarget { get; set; }
    }

    /// <summary>
    /// Locates third-party engines under the user-configured engines root
    /// (%LocalAppData%\ManjarXBridge\engines by default). Availability is a real on-disk check.
    /// </summary>
    public interface IEngineLocator
    {
        string RootPath { get; }
        bool IsEnginePresent(string relativeFolder);
    }
}
