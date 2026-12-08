using System;
using System.IO;
using System.Linq;
using ManjarXBridge.Logging;
using Xunit;

namespace ManjarXBridge.Tests
{
    public class LoggerTests : IDisposable
    {
        private readonly string _root;

        public LoggerTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "mxb-logtests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, true); } catch { }
        }

        [Fact]
        public void Logger_WritesToLauncherLog()
        {
            var logger = Logger.Create(_root);
            logger.Info("test", "hello launcher");
            var path = Path.Combine(_root, "logs", "launcher.log");
            Assert.True(File.Exists(path));
            Assert.Contains("hello launcher", File.ReadAllText(path));
            logger.Dispose();
        }

        [Fact]
        public void Logger_Rotates_WhenFileExceedsLimit()
        {
            var sink = new RotatingFileSink(Path.Combine(_root, "logs", "launcher.log"), maxFileBytes: 2048, maxArchivedFiles: 3);
            var logger = new Logger();
            logger.AddSink(sink);

            var noise = new string('x', 200);
            for (int i = 0; i < 40; i++)
            {
                logger.Info("test", $"line {i}: {noise}");
            }

            var archived = Directory.GetFiles(Path.Combine(_root, "logs"), "launcher.log.*");
            Assert.True(archived.Length >= 1);
            logger.Dispose();
        }

        [Fact]
        public void LogSanitizer_RedactsTokens()
        {
            var result = LogSanitizer.Sanitize("pushing with github_pat_11B3ERFNY0abcdefghij12345 and ghp_ABCDEFGHIJKLMNOPQRSTUVWXYZ1234 password=hunter2");
            Assert.DoesNotContain("github_pat_11B3ERFNY0", result);
            Assert.DoesNotContain("ghp_ABCDEFGHIJKLMNOPQRSTUVWXYZ", result);
            Assert.DoesNotContain("hunter2", result);
            Assert.Contains("[REDACTED]", result);
        }

        [Fact]
        public void LogSanitizer_KeepsNormalText()
        {
            var result = LogSanitizer.Sanitize("Hardware snapshot captured in 123 ms.");
            Assert.Equal("Hardware snapshot captured in 123 ms.", result);
        }

        [Fact]
        public void MemorySink_KeepsRingBufferCapacity()
        {
            var sink = new MemorySink(5);
            var logger = new Logger();
            logger.AddSink(sink);
            for (int i = 0; i < 20; i++)
            {
                logger.Info("test", "msg " + i);
            }
            var snapshot = sink.Snapshot();
            Assert.Equal(5, snapshot.Count);
            Assert.Equal("msg 19", snapshot.Last().Message);
            logger.Dispose();
        }

        [Fact]
        public void LogFileReader_ReadsTail()
        {
            var path = Path.Combine(_root, "tail.log");
            File.WriteAllLines(path, Enumerable.Range(1, 100).Select(i => "line " + i));
            var lines = LogFileReader.ReadLastLines(path, 10);
            Assert.Equal(10, lines.Count);
            Assert.Equal("line 100", lines.Last());
        }

        [Fact]
        public void Clear_TruncatesActiveFile()
        {
            var path = Path.Combine(_root, "logs", "launcher.log");
            var sink = new RotatingFileSink(path);
            var logger = new Logger();
            logger.AddSink(sink);
            logger.Info("test", "before clear");
            Assert.True(File.Exists(path) && File.ReadAllText(path).Length > 0);

            sink.Clear();
            Assert.Equal(0, new FileInfo(path).Length);
            logger.Dispose();
        }
    }
}
