namespace ManjarXBridge.Logging
{
    public interface ILogSink
    {
        void Emit(LogEvent logEvent);
    }
}
