using System;
using System.IO;
using ManjarXBridge.Core.Games;
using ManjarXBridge.Core.Launcher;
using ManjarXBridge.Core.Performance;
using Xunit;

namespace ManjarXBridge.Tests
{
    public class CoreModelTests
    {
        [Fact]
        public void GameEntry_Validate_RequiresExistingExe()
        {
            var missing = new GameEntry { Name = "X", ExecutablePath = @"C:\definitely\missing\game.exe" };
            Assert.Contains(missing.Validate(), i => i.Contains("not found"));

            var temp = Path.Combine(Path.GetTempPath(), "mxb-testgame-" + Guid.NewGuid().ToString("N") + ".exe");
            File.WriteAllText(temp, "MZ fake exe");
            try
            {
                var valid = new GameEntry { Name = "Y", ExecutablePath = temp };
                Assert.Empty(valid.Validate());
            }
            finally
            {
                File.Delete(temp);
            }
        }

        [Fact]
        public void GameEntry_EffectiveWorkingDirectory_FallsBackToExeFolder()
        {
            var exe = Path.Combine(Path.GetTempPath(), "mxb-wdtest-" + Guid.NewGuid().ToString("N") + ".exe");
            var game = new GameEntry { Name = "Z", ExecutablePath = exe };
            Assert.Equal(Path.GetDirectoryName(exe), game.EffectiveWorkingDirectory);
            game.WorkingDirectory = Path.Combine(Path.GetTempPath(), "custom-wd");
            Assert.Equal(Path.Combine(Path.GetTempPath(), "custom-wd"), game.EffectiveWorkingDirectory);
        }

        [Fact]
        public void LaunchRequest_CombinesArguments()
        {
            var exe = Path.Combine(Path.GetTempPath(), "wd", "bar.exe");
            var game = new GameEntry
            {
                Name = "Args",
                ExecutablePath = exe,
                Arguments = "-windowed"
            };
            var request = LaunchRequest.FromGame(game, "-novid");
            Assert.Contains("-windowed", request.Arguments);
            Assert.Contains("-novid", request.Arguments);
            Assert.Equal(Path.GetDirectoryName(exe), request.WorkingDirectory);
        }

        [Fact]
        public void LaunchRequest_NoExtraArgs_GivesCleanString()
        {
            var game = new GameEntry { Name = "A", ExecutablePath = @"C:\g.exe", Arguments = "" };
            var request = LaunchRequest.FromGame(game, null);
            Assert.Equal("", request.Arguments);
        }

        [Fact]
        public void PerformanceCatalog_HasFourHonestProfiles()
        {
            Assert.Equal(4, PerformanceProfileCatalog.All.Count);
            Assert.All(PerformanceProfileCatalog.All, p =>
            {
                Assert.False(p.AppliesSystemChanges, "v0.1 profiles must never claim to apply system changes");
                Assert.Contains("only", p.StatusNote);
            });
            Assert.NotNull(PerformanceProfileCatalog.Get(PerformanceProfileKind.Custom));
        }

        [Fact]
        public void ByteFormatter_FormatsReadableSizes()
        {
            Assert.Equal("512 B", ManjarXBridge.Core.Helpers.ByteFormatter.FormatBytes(512L));
            Assert.Equal("2 KB", ManjarXBridge.Core.Helpers.ByteFormatter.FormatBytes(2048L));
            Assert.Equal("1.5 GB", ManjarXBridge.Core.Helpers.ByteFormatter.FormatBytes((long)(1.5 * 1024 * 1024 * 1024)));
            Assert.Equal("Unknown", ManjarXBridge.Core.Helpers.ByteFormatter.FormatBytes((long?)null));
        }

        [Fact]
        public void DetectedValue_Unknown_DisplaysUnknown()
        {
            var value = ManjarXBridge.Core.Detection.DetectedValue<string>.Unknown("WMI test");
            Assert.False(value.HasValue);
            Assert.Equal("Unknown", value.Display);
        }

        [Fact]
        public void MemoryInfo_ComputesUsedPercent()
        {
            var memory = new ManjarXBridge.Core.Hardware.MemoryInfo
            {
                TotalBytes = new ManjarXBridge.Core.Detection.DetectedValue<long>(16L * 1024 * 1024 * 1024, "test"),
                AvailableBytes = new ManjarXBridge.Core.Detection.DetectedValue<long>(8L * 1024 * 1024 * 1024, "test")
            };
            Assert.Equal(50.0, memory.UsedPercent);
            Assert.Equal(8L * 1024 * 1024 * 1024, memory.UsedBytes);
        }

        [Fact]
        public void MemoryInfo_WithUnknowns_ReturnsNullDerivedValues()
        {
            var memory = ManjarXBridge.Core.Hardware.MemoryInfo.Unknown();
            Assert.Null(memory.UsedPercent);
            Assert.Null(memory.UsedBytes);
        }
    }
}
