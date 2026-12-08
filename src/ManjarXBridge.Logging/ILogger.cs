using System;

namespace ManjarXBridge.Logging
{
    public interface ILogger : IDisposable
    {
        void Debug(string category, string message, Exception exception = null);
        void Info(string category, string message, Exception exception = null);
        void Warn(string category, string message, Exception exception = null);
        void Error(string category, string message, Exception exception = null);
        void Fatal(string category, string message, Exception exception = null);
        void Log(LogEvent logEvent);

        /// <summary>Raised for every event after it has been written to all sinks (for live UI tailing).</summary>
        event Action<LogEvent> Emitted;
    }
}
