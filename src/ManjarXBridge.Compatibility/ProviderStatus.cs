namespace ManjarXBridge.Compatibility
{
    /// <summary>
    /// Honest status of a compatibility/rendering provider. The UI shows exactly this;
    /// nothing reports "Available" unless it has actually been detected on this machine.
    /// </summary>
    public enum ProviderStatus
    {
        Available,
        NotInstalled,
        UnsupportedHardware,
        NotImplemented
    }
}
