using System;

namespace ManjarXBridge.Logging
{
    public sealed class LogEvent
    {
        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
        public LogLevel Level { get; set; } = LogLevel.Info;
        public string Category { get; set; } = "app";
        public string Message { get; set; } = "";
        public string ExceptionText { get; set; }
    }
}
