using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using ManjarXBridge.Configuration;
using ManjarXBridge.GtaSupport.Gpu;
using ManjarXBridge.GtaSupport.GtaGame;
using ManjarXBridge.GtaSupport.Memory;
using ManjarXBridge.GtaSupport.Runtime;
using ManjarXBridge.Core.Performance;
using ManjarXBridge.Logging;
using Xunit;

namespace ManjarXBridge.Tests
{
    // ================= Runtime version detection =================

    public class OldWolfVersionTests
    {
        [Theory]
        [InlineData("v0.3.4", "0.3.4")]
        [InlineData("0.3.4", "0.3.4")]
        [InlineData("V0.3.3.1", "0.3.3.1")]
        [InlineData("OldWolf 0.2.9 ", "0.2.9")]
        [InlineData("0.3.4-beta", "0.3.4")]
        public void TryParse_ParsesUpstreamVersionShapes(string input, string expected)
        {
            var parsed = OldWolfVersion.TryParse(input);
            Assert.NotNull(parsed);
            Assert.Equal(expected, parsed.ToString());
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("garbage")]
        [InlineData("v.")]
        public void TryParse_RejectsInvalid(string input)
        {
            Assert.Null(OldWolfVersion.TryParse(input));
        }

        [Fact]
        public void Comparison_IsNumeric_IncludingHotfixVersions()
        {
            Assert.True(OldWolfVersion.IsNewerThan("v0.3.4", "0.3.3.1"));
            Assert.True(OldWolfVersion.IsNewerThan("0.3.3.1", "v0.3.3"));
            Assert.False(OldWolfVersion.IsNewerThan("0.3.3", "0.3.3.1"));
            Assert.False(OldWolfVersion.IsAtLeast("0.3.0", "0.3.1"));
            Assert.True(OldWolfVersion.IsAtLeast("0.3.1", "0.3.1"));
        }

        [Fact]
        public void CapabilityGates_MatchUpstreamReleaseNotes()
        {
            // Frame generation was introduced in Old Wolf v0.3.1 (release notes).
            Assert.False(OldWolfCapabilities.SupportsFrameGeneration("0.3.0"));
            Assert.True(OldWolfCapabilities.SupportsFrameGeneration("0.3.1"));
            Assert.True(OldWolfCapabilities.SupportsFrameGeneration("0.3.4"));
            // FSR is documented for the rx580 runtime line (README).
            Assert.True(OldWolfCapabilities.SupportsFsr("0.3.4"));
            Assert.False(OldWolfCapabilities.SupportsFrameGeneration(null));
        }
    }

    // ================= SHA-256 verification =================

    public class Sha256VerificationTests
    {
        private static string ShaOf(byte[] bytes)
        {
            using (var sha = SHA256.Create())
            {
                return RuntimePackageVerifier.ToHex(sha.ComputeHash(bytes));
            }
        }

        [Fact]
        public void VerifySha256_AcceptsMatchingDigest()
        {
            var path = Path.Combine(Path.GetTempPath(), "manjar-test-" + Guid.NewGuid().ToString("N") + ".bin");
            var bytes = System.Text.Encoding.UTF8.GetBytes("OldWolf-rx580-simo.zip test payload");
            File.WriteAllBytes(path, bytes);
            try
            {
                var digest = ShaOf(bytes);
                Assert.True(RuntimePackageVerifier.VerifySha256(path, digest));
                Assert.Equal(digest, RuntimePackageVerifier.ComputeSha256(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void VerifySha256_RejectsMismatchOrMissingDigest()
        {
            var path = Path.Combine(Path.GetTempPath(), "manjar-test-" + Guid.NewGuid().ToString("N") + ".bin");
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            try
            {
                Assert.False(RuntimePackageVerifier.VerifySha256(path, new string('a', 64)));
                Assert.False(RuntimePackageVerifier.VerifySha256(path, null));
                Assert.False(RuntimePackageVerifier.VerifySha256(path, ""));
                Assert.False(RuntimePackageVerifier.VerifySha256(path, "not-a-digest"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void ParseReleasesJson_ExtractsAssetAndDigests()
        {
            const string json = @"[{""tag_name"":""v0.3.4"",""name"":""Old Wolf v0.3.4"",""prerelease"":true,
""html_url"":""https://github.com/bymsec/victory-rx580/releases/tag/v0.3.4"",
""body"":""Assets: OldWolf-rx580-simo.zip sha256:995639a3fdf6d0032ff54301875f738b626e56ed5456b6a0ac7e6a66321561ca"",
""assets"":[{""name"":""OldWolf-rx580-simo.zip"",""browser_download_url"":""https://example.com/OldWolf-rx580-simo.zip"",""size"":68400000,""digest"":""sha256:995639a3fdf6d0032ff54301875f738b626e56ed5456b6a0ac7e6a66321561ca""}]}]";
            var releases = GitHubReleaseClient.ParseReleasesJson(json);
            var release = Assert.Single(releases);
            Assert.Equal("v0.3.4", release.Tag);
            Assert.Equal("OldWolf-rx580-simo.zip", release.AssetName);
            Assert.Equal("995639a3fdf6d0032ff54301875f738b626e56ed5456b6a0ac7e6a66321561ca", release.Sha256);
            Assert.Equal("GitHub asset digest", release.Sha256Source);
        }

        [Fact]
        public void ExtractBodyDigest_FindsDigestInReleaseNotes()
        {
            var body = "Some notes\r\n* OldWolf-rx580-simo.zip sha256:2a072bfdb0baeb831ad267a4eaaa22842cef3f568ecda259d31af38d938e0c26\r\nend";
            Assert.Equal("2a072bfdb0baeb831ad267a4eaaa22842cef3f568ecda259d31af38d938e0c26",
                GitHubReleaseClient.ExtractBodyDigest(body));
            Assert.Null(GitHubReleaseClient.ExtractBodyDigest("no digest here"));
            // Short/invalid hex strings are not accepted.
            Assert.Null(GitHubReleaseClient.ExtractBodyDigest("sha256:12345"));
        }
    }

    // ================= Safe archive extraction =================

    public class SafeExtractionTests
    {
        private static string CreateArchive(Dictionary<string, byte[]> entries)
        {
            var zipPath = Path.Combine(Path.GetTempPath(), "manjar-zip-" + Guid.NewGuid().ToString("N") + ".zip");
            using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                foreach (var entry in entries)
                {
                    var zipEntry = archive.CreateEntry(entry.Key);
                    using (var stream = zipEntry.Open())
                    {
                        stream.Write(entry.Value, 0, entry.Value.Length);
                    }
                }
            }
            return zipPath;
        }

        [Fact]
        public void SafeExtract_ExtractsNormalEntries()
        {
            var zip = CreateArchive(new Dictionary<string, byte[]>
            {
                { "OldWolf.exe", System.Text.Encoding.UTF8.GetBytes("runtime") },
                { "docs/NOTES.md", System.Text.Encoding.UTF8.GetBytes("# notes") },
                { "LICENSE", System.Text.Encoding.UTF8.GetBytes("GPL-3.0-or-later") }
            });
            var target = Path.Combine(Path.GetTempPath(), "manjar-extract-" + Guid.NewGuid().ToString("N"));
            try
            {
                var extracted = RuntimePackageVerifier.SafeExtract(zip, target);
                Assert.Equal(3, extracted.Count);
                Assert.True(File.Exists(Path.Combine(target, "OldWolf.exe")));
                Assert.True(File.Exists(Path.Combine(target, "docs", "NOTES.md")));
                Assert.True(File.Exists(Path.Combine(target, "LICENSE")));
            }
            finally
            {
                File.Delete(zip);
                Directory.Delete(target, true);
            }
        }

        [Fact]
        public void SafeExtract_BlocksPathTraversal()
        {
            var zip = CreateArchive(new Dictionary<string, byte[]>
            {
                { "../evil.txt", System.Text.Encoding.UTF8.GetBytes("nope") },
                { "safe.txt", System.Text.Encoding.UTF8.GetBytes("ok") }
            });
            var target = Path.Combine(Path.GetTempPath(), "manjar-extract-" + Guid.NewGuid().ToString("N"));
            try
            {
                // Traversal entries are rejected (never extracted); safe entries are kept.
                var extracted = RuntimePackageVerifier.SafeExtract(zip, target);
                Assert.Single(extracted);
                Assert.True(File.Exists(Path.Combine(target, "safe.txt")));
                Assert.False(File.Exists(Path.Combine(target, "evil.txt")));
                var outside = Path.GetFullPath(Path.Combine(target, "..", "evil.txt"));
                Assert.False(File.Exists(outside));
            }
            finally
            {
                File.Delete(zip);
                if (Directory.Exists(target))
                {
                    Directory.Delete(target, true);
                }
            }
        }

        [Fact]
        public void SafeExtract_RejectsAbsoluteAndDrivePaths()
        {
            Assert.Null(RuntimePackageVerifier.SanitizeEntryName("/abs/path.exe"));
            Assert.Null(RuntimePackageVerifier.SanitizeEntryName("C:\\Windows\\evil.exe"));
            Assert.Null(RuntimePackageVerifier.SanitizeEntryName("a/../b.exe"));
            Assert.Equal(Path.Combine("a", "b.exe"), RuntimePackageVerifier.SanitizeEntryName("a/b.exe"));
            Assert.Null(RuntimePackageVerifier.SanitizeEntryName(""));
        }

        [Fact]
        public void PreserveLicenseFiles_CopiesUpstreamNotices()
        {
            var dir = Path.Combine(Path.GetTempPath(), "manjar-license-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "LICENSE"), "GPL-3.0-or-later");
            File.WriteAllText(Path.Combine(dir, "NOTICES.md"), "thanks");
            File.WriteAllText(Path.Combine(dir, "OldWolf.exe"), "binary");
            try
            {
                var copied = RuntimePackageVerifier.PreserveLicenseFiles(dir, null);
                Assert.Contains("LICENSE", copied);
                Assert.Contains("NOTICES.md", copied);
                Assert.DoesNotContain("OldWolf.exe", copied);
                Assert.True(File.Exists(Path.Combine(dir, "licenses", "LICENSE")));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }

    // ================= Game executable detection =================

    public class GtaGameValidatorTests
    {
        [Fact]
        public void Validate_ReportsExecutableFound()
        {
            var dir = Path.Combine(Path.GetTempPath(), "manjar-game-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "game_scarlett_master.exe"), "fake exe for tests only");
            try
            {
                var report = GtaGameValidator.Validate(dir);
                Assert.True(report.ExecutableFound);
                Assert.True(report.AllMandatoryChecksPassed);
                Assert.Contains(report.Checks, c => c.Name.Contains("game_scarlett_master.exe") && c.Passed);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void Validate_ReportsMissingExecutable()
        {
            var dir = Path.Combine(Path.GetTempPath(), "manjar-game-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var report = GtaGameValidator.Validate(dir);
                Assert.False(report.ExecutableFound);
                Assert.False(report.AllMandatoryChecksPassed);
                Assert.Contains(report.Checks, c => c.Name.Contains("game_scarlett_master.exe") && !c.Passed);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void Validate_ReportsMissingFolder()
        {
            var report = GtaGameValidator.Validate(Path.Combine(Path.GetTempPath(), "does-not-exist-" + Guid.NewGuid().ToString("N")));
            Assert.False(report.ExecutableFound);
            var folderCheck = report.Checks.First(c => c.Name == "Game folder exists");
            Assert.False(folderCheck.Passed);
        }

        [Fact]
        public void Validate_EmptyFolderSelection()
        {
            var report = GtaGameValidator.Validate("");
            Assert.False(report.ExecutableFound);
            Assert.NotNull(report.ShaderPreparationStatus);
            Assert.Contains("Old Wolf", report.ShaderPreparationStatus);
        }
    }

    // ================= RX 580 / Polaris identification =================

    public class PolarisCatalogTests
    {
        [Fact]
        public void Identifies_Rx580_ByDeviceId()
        {
            var info = PolarisCatalog.Identify("Radeon RX 580 Series", "PCI\\VEN_1002&DEV_67DF&SUBSYS_22801458&REV_8C");
            Assert.True(info.IsPolaris);
            Assert.False(info.NativeMeshShaderSupport.Value);
            Assert.Equal("67DF", info.PciDeviceId);
            Assert.Contains("Ellesmere", info.Architecture);
            Assert.NotNull(info.CapabilitySource);
        }

        [Fact]
        public void Identifies_Rx590_AndGme_ByDeviceIdOrName()
        {
            var byName = PolarisCatalog.Identify("AMD Radeon RX 590 GME", null);
            Assert.True(byName.IsPolaris);
            Assert.Equal("AMD Radeon RX 590 GME", byName.Family);

            var byId = PolarisCatalog.Identify(null, "PCI\\VEN_1002&DEV_67DF&SUBSYS_00000000");
            Assert.True(byId.IsPolaris);
        }

        [Fact]
        public void Identifies_OtherPolarisParts()
        {
            Assert.True(PolarisCatalog.Identify("Radeon RX 570 Series", "PCI\\VEN_1002&DEV_67E8").IsPolaris);
            Assert.True(PolarisCatalog.Identify("Radeon RX 550", "PCI\\VEN_1002&DEV_699F").IsPolaris);
        }

        [Fact]
        public void RejectsNonPolarisGpus()
        {
            var nvidia = PolarisCatalog.Identify("NVIDIA GeForce RTX 4090", "PCI\\VEN_10DE&DEV_2684");
            Assert.False(nvidia.IsPolaris);
            Assert.Null(nvidia.NativeMeshShaderSupport);

            var intel = PolarisCatalog.Identify("Intel Iris Xe", null);
            Assert.False(intel.IsPolaris);
        }

        [Fact]
        public void MeshShaderCapabilityIsNeverInvented()
        {
            // Every Polaris verdict must state the static-table source; no Polaris part
            // may ever claim native mesh shader support.
            foreach (var pnp in new[] { "PCI\\VEN_1002&DEV_67DF", "PCI\\VEN_1002&DEV_699F", "PCI\\VEN_1002&DEV_67C0" })
            {
                var info = PolarisCatalog.Identify("Radeon", pnp);
                Assert.True(info.IsPolaris);
                Assert.False(info.NativeMeshShaderSupport.Value);
                Assert.NotNull(info.CapabilitySource);
            }
        }
    }

    // ================= Memory advisor (16 GB configuration) =================

    public class MemoryAdvisorTests
    {
        private static Core.Helpers.NativeMemoryStatus.MemoryStatus Kernel(long totalGb, long availGb, long commitLimitGb, long commitAvailGb)
        {
            var gb = 1024L * 1024 * 1024;
            return new Core.Helpers.NativeMemoryStatus.MemoryStatus
            {
                IsValid = true,
                TotalPhysBytes = totalGb * gb,
                AvailPhysBytes = availGb * gb,
                CommitLimitBytes = commitLimitGb * gb,
                CommitAvailableBytes = commitAvailGb * gb
            };
        }

        [Fact]
        public void SixteenGbWithSmallPageFile_ProducesWarnings()
        {
            var findings = MemoryAdvisor.Evaluate(new MemoryFacts
            {
                KernelStatus = Kernel(16, 5, 18, 8),
                PageFiles = new List<PageFileInfo>
                {
                    new PageFileInfo { Path = "C:\\pagefile.sys", CurrentSizeMb = 2048, PeakUsageMb = 1900 }
                }
            });
            Assert.Contains(findings, f => f.Title.Contains("experimental") && f.Level == MemoryFinding.LevelWarning);
            Assert.Contains(findings, f => f.Title.Contains("Commit limit below"));
            Assert.Contains(findings, f => f.Title.Contains("smaller than the recommended size"));
        }

        [Fact]
        public void SixteenGbWith24GbPageFile_ClearsTheCommitWarning()
        {
            var findings = MemoryAdvisor.Evaluate(new MemoryFacts
            {
                KernelStatus = Kernel(16, 8, 40, 20),
                PageFiles = new List<PageFileInfo>
                {
                    new PageFileInfo { Path = "C:\\pagefile.sys", CurrentSizeMb = 24576, PeakUsageMb = 8000 }
                }
            });
            Assert.DoesNotContain(findings, f => f.Title.Contains("Commit limit below"));
            Assert.Contains(findings, f => f.Title.Contains("Commit limit meets"));
            // Still experimental (16 GB RAM itself).
            Assert.Contains(findings, f => f.Title.Contains("experimental"));
        }

        [Fact]
        public void NoPageFile_IsDanger()
        {
            var findings = MemoryAdvisor.Evaluate(new MemoryFacts
            {
                KernelStatus = Kernel(16, 6, 16, 4),
                PageFiles = new List<PageFileInfo>()
            });
            Assert.Contains(findings, f => f.Level == MemoryFinding.LevelDanger && f.Title.Contains("No page file"));
            Assert.True(MemoryAdvisor.HasDanger(findings));
        }

        [Fact]
        public void InsufficientCommitHeadroom_IsDanger()
        {
            // 23 GB used of a 40 GB limit -> only 17 GB headroom (< 20 GB needed).
            var findings = MemoryAdvisor.Evaluate(new MemoryFacts
            {
                KernelStatus = Kernel(16, 2, 40, 17),
                PageFiles = new List<PageFileInfo>
                {
                    new PageFileInfo { Path = "C:\\pagefile.sys", CurrentSizeMb = 24576, PeakUsageMb = 0 }
                }
            });
            Assert.Contains(findings, f => f.Level == MemoryFinding.LevelDanger && f.Title.Contains("commit headroom"));
            Assert.True(MemoryAdvisor.HasDanger(findings));
        }

        [Fact]
        public void ThirtyTwoGbSystem_IsComfortable()
        {
            var findings = MemoryAdvisor.Evaluate(new MemoryFacts
            {
                KernelStatus = Kernel(32, 15, 48, 30),
                PageFiles = new List<PageFileInfo>
                {
                    new PageFileInfo { Path = "C:\\pagefile.sys", CurrentSizeMb = 16384, PeakUsageMb = 100, SystemManaged = true }
                }
            });
            Assert.Contains(findings, f => f.Title.Contains("RAM matches"));
            Assert.False(MemoryAdvisor.HasDanger(findings));
        }

        [Fact]
        public void InvalidKernelStatus_WarnsAndNeverClaims()
        {
            var findings = MemoryAdvisor.Evaluate(new MemoryFacts
            {
                KernelStatus = new Core.Helpers.NativeMemoryStatus.MemoryStatus { IsValid = false }
            });
            Assert.Contains(findings, f => f.Title.Contains("unavailable"));
        }

        [Fact]
        public void AdvisorNotes_NeverPromiseSilentChanges()
        {
            var notes = MemoryAdvisor.GetPageFileAdvisorNotes();
            Assert.Contains(notes, n => n.Contains("never") || n.Contains("MANJAR will not change"));
            Assert.Contains(notes, n => n.Contains("40 GB"));
        }
    }

    // ================= Settings persistence (v0.2 schema) =================

    public class GtaSettingsPersistenceTests : IDisposable
    {
        private readonly string _root;
        private readonly TestLogger _log = new TestLogger();

        public GtaSettingsPersistenceTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "manjar-settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [Fact]
        public void GtaAndBenchmarkSections_RoundTrip()
        {
            var store = new SettingsStore(_log, _root);
            store.Load();
            store.Current.Gta.GameFolder = "D:\\Games\\GTA6";
            store.Current.Gta.SelectedGtaProfile = "rx580-balanced";
            store.Current.Gta.GraphicsProfiles.Add(new GtaGraphicsProfile
            {
                Id = "current",
                RuntimeVersion = "0.3.4",
                OutputResolution = "1664x936",
                GraphicsProfile = "Balanced",
                Upscaler = "TitleNative",
                FrameGeneration = "3x",
                FrameGenerationTarget = "Gpu"
            });
            store.Current.Benchmark.WarmupSeconds = 45;
            store.Current.Benchmark.PresentMonPath = "C:\\tools\\PresentMon.exe";
            store.Save(store.Current);

            var reloaded = new SettingsStore(_log, _root);
            reloaded.Load();
            Assert.Equal("D:\\Games\\GTA6", reloaded.Current.Gta.GameFolder);
            Assert.Equal("rx580-balanced", reloaded.Current.Gta.SelectedGtaProfile);
            var profile = Assert.Single(reloaded.Current.Gta.GraphicsProfiles);
            Assert.Equal("0.3.4", profile.RuntimeVersion);
            Assert.Equal("3x", profile.FrameGeneration);
            Assert.Equal(45, reloaded.Current.Benchmark.WarmupSeconds);
            Assert.Equal(3, reloaded.Current.SettingsVersion);
        }

        [Fact]
        public void V1SettingsFile_MigratesToV3WithoutLoss()
        {
            var store = new SettingsStore(_log, _root);
            Directory.CreateDirectory(Path.GetDirectoryName(store.SettingsFilePath));
            const string v1Json = @"{""SettingsVersion"":1,""AppVersionAtLastSave"":""0.1.1"",
""Theme"":{""WindowTheme"":""Carbon"",""Accent"":""IrisBlue""},
""Games"":[],""Performance"":{""SelectedProfile"":2}}";
            File.WriteAllText(store.SettingsFilePath, v1Json);

            store.Load();
            Assert.Equal(3, store.Current.SettingsVersion);
            Assert.Equal("Carbon", store.Current.Theme.WindowTheme);
            Assert.Equal(PerformanceProfileKind.HighPerformance, store.Current.Performance.SelectedProfile);
            Assert.NotNull(store.Current.Gta);
            Assert.NotNull(store.Current.Benchmark);
            Assert.NotNull(store.Current.Audio);
            Assert.NotNull(store.Current.Experience);
            Assert.Equal("rx580-performance", store.Current.Gta.SelectedGtaProfile);
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, true); } catch { }
        }
    }
}
