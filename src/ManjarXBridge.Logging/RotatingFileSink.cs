using System;
using System.IO;
using System.Text;

namespace ManjarXBridge.Logging
{
    /// <summary>
    /// Size-based rotating file sink. Keeps launcher.log plus numbered archives
    /// (launcher.1.log ... launcher.N.log). All writes are serialized through a lock.
    /// </summary>
    public sealed class RotatingFileSink : ILogSink
    {
        private readonly object _lock = new object();
        private readonly string _path;
        private readonly long _maxFileBytes;
        private readonly int _maxArchivedFiles;

        public RotatingFileSink(string filePath, long maxFileBytes = 2 * 1024 * 1024, int maxArchivedFiles = 10)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("File path is required.", nameof(filePath));
            }
            _path = filePath;
            _maxFileBytes = maxFileBytes;
            _maxArchivedFiles = Math.Max(1, maxArchivedFiles);

            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }

        public string FilePath => _path;

        public void Emit(LogEvent logEvent)
        {
            try
            {
                var line = FormatLine(logEvent);
                lock (_lock)
                {
                    RotateIfNeeded(line.Length * 2 + 128);
                    File.AppendAllText(_path, line + Environment.NewLine, new UTF8Encoding(false));
                }
            }
            catch
            {
                // Logging must never crash the application.
            }
        }

        /// <summary>Truncates the active log file (used by the Logs page "Clear" action).</summary>
        public void Clear()
        {
            try
            {
                lock (_lock)
                {
                    if (File.Exists(_path))
                    {
                        File.WriteAllText(_path, string.Empty, new UTF8Encoding(false));
                    }
                }
            }
            catch
            {
            }
        }

        private static string FormatLine(LogEvent e)
        {
            var sb = new StringBuilder(128);
            sb.Append(e.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss.fff 'UTC'"));
            sb.Append(" [").Append(LevelName(e.Level)).Append("] ");
            sb.Append('[').Append(e.Category ?? "app").Append("] ");
            sb.Append(LogSanitizer.Sanitize(e.Message));
            if (!string.IsNullOrWhiteSpace(e.ExceptionText))
            {
                sb.Append("  ||  ").Append(LogSanitizer.Sanitize(e.ExceptionText).Replace(Environment.NewLine, " | "));
            }
            return sb.ToString();
        }

        private static string LevelName(LogLevel level)
        {
            switch (level)
            {
                case LogLevel.Trace: return "TRACE";
                case LogLevel.Debug: return "DEBUG";
                case LogLevel.Info: return "INFO ";
                case LogLevel.Warn: return "WARN ";
                case LogLevel.Error: return "ERROR";
                case LogLevel.Fatal: return "FATAL";
                default: return "INFO ";
            }
        }

        private void RotateIfNeeded(int incomingBytes)
        {
            try
            {
                if (!File.Exists(_path))
                {
                    return;
                }
                var info = new FileInfo(_path);
                if (info.Length + incomingBytes <= _maxFileBytes)
                {
                    return;
                }

                // Shift launcher.N.log -> launcher.N+1.log, then launcher.log -> launcher.1.log
                for (int i = _maxArchivedFiles - 1; i >= 1; i--)
                {
                    var from = ArchivePath(i);
                    var to = ArchivePath(i + 1);
                    if (File.Exists(from))
                    {
                        if (File.Exists(to))
                        {
                            File.Delete(to);
                        }
                        File.Move(from, to);
                    }
                }
                var first = ArchivePath(1);
                if (File.Exists(first))
                {
                    File.Delete(first);
                }
                File.Move(_path, first);
            }
            catch
            {
                // Rotation failures must not break logging.
            }
        }

        private string ArchivePath(int index)
        {
            return _path + "." + index;
        }
    }
}
