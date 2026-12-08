using System;
using System.Collections.Generic;

namespace ManjarXBridge.Logging
{
    public sealed class Logger : ILogger
    {
        private readonly List<ILogSink> _sinks = new List<ILogSink>();

        public event Action<LogEvent> Emitted;

        public static Logger Create(string dataRoot, int memoryCapacity = 1000)
        {
            var logger = new Logger();
            var logDir = System.IO.Path.Combine(dataRoot, "logs");
            logger.AddSink(new RotatingFileSink(System.IO.Path.Combine(logDir, "launcher.log")));
            logger.AddSink(new MemorySink(memoryCapacity));
            return logger;
        }

        public void AddSink(ILogSink sink)
        {
            if (sink != null)
            {
                _sinks.Add(sink);
            }
        }

        public RotatingFileSink FileSink
        {
            get
            {
                foreach (var s in _sinks)
                {
                    var fileSink = s as RotatingFileSink;
                    if (fileSink != null)
                    {
                        return fileSink;
                    }
                }
                return null;
            }
        }

        public MemorySink Memory
        {
            get
            {
                foreach (var s in _sinks)
                {
                    var memorySink = s as MemorySink;
                    if (memorySink != null)
                    {
                        return memorySink;
                    }
                }
                return null;
            }
        }

        public void Debug(string category, string message, Exception exception = null) => Write(LogLevel.Debug, category, message, exception);
        public void Info(string category, string message, Exception exception = null) => Write(LogLevel.Info, category, message, exception);
        public void Warn(string category, string message, Exception exception = null) => Write(LogLevel.Warn, category, message, exception);
        public void Error(string category, string message, Exception exception = null) => Write(LogLevel.Error, category, message, exception);
        public void Fatal(string category, string message, Exception exception = null) => Write(LogLevel.Fatal, category, message, exception);

        public void Log(LogEvent logEvent)
        {
            if (logEvent == null)
            {
                return;
            }
            Write(logEvent.Level, logEvent.Category, logEvent.Message);
        }

        private void Write(LogLevel level, string category, string message, Exception exception = null)
        {
            var evt = new LogEvent
            {
                TimestampUtc = DateTime.UtcNow,
                Level = level,
                Category = category ?? "app",
                Message = message ?? "",
                ExceptionText = exception == null ? null : exception.ToString()
            };

            for (int i = 0; i < _sinks.Count; i++)
            {
                try
                {
                    _sinks[i].Emit(evt);
                }
                catch
                {
                }
            }

            try
            {
                Emitted?.Invoke(evt);
            }
            catch
            {
                // Subscribers must never break logging.
            }
        }

        public void Dispose()
        {
            Emitted = null;
            _sinks.Clear();
        }
    }

    /// <summary>No-op logger for unit tests and early bootstrap.</summary>
    public sealed class NullLogger : ILogger
    {
#pragma warning disable 0067
        public event Action<LogEvent> Emitted;
#pragma warning restore 0067
        public void Debug(string category, string message, Exception exception = null) { }
        public void Info(string category, string message, Exception exception = null) { }
        public void Warn(string category, string message, Exception exception = null) { }
        public void Error(string category, string message, Exception exception = null) { }
        public void Fatal(string category, string message, Exception exception = null) { }
        public void Log(LogEvent logEvent) { }
        public void Dispose() { }
    }
}
