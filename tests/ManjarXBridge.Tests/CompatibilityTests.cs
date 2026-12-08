using System;
using System.Collections.Generic;
using System.Linq;
using ManjarXBridge.Compatibility;
using ManjarXBridge.Logging;
using Xunit;

namespace ManjarXBridge.Tests
{
    public class CompatibilityTests : IDisposable
    {
        private readonly string _enginesRoot;

        public CompatibilityTests()
        {
            _enginesRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mxb-engines-" + Guid.NewGuid().ToString("N"));
        }

        public void Dispose()
        {
            try { System.IO.Directory.Delete(_enginesRoot, true); } catch { }
        }

        private CompatibilityRegistry CreateRegistry()
        {
            var logger = new Logger();
            logger.AddSink(new MemorySink(10));
            var locator = new EngineLocator(() => _enginesRoot);
            return new CompatibilityRegistry(logger, locator);
        }

        [Fact]
        public void AllSixProviderInterfaces_ArePresent()
        {
            var registry = CreateRegistry();
            var descriptors = registry.BuildDescriptors();

            var ids = descriptors.Select(d => d.Id).ToList();
            Assert.Contains("core.runtime-bridge", ids);
            Assert.Contains("render.shader-translation", ids);
            Assert.Contains("render.mesh-shader-emulation", ids);
            Assert.Contains("render.fsr-upscaler", ids);
            Assert.Contains("render.frame-generation", ids);
            Assert.Contains("gpu.low-end-rendering-paths", ids);
            Assert.Equal(6, descriptors.Count);
        }

        [Fact]
        public void NoProvider_ClaimsAvailable_WhenNoEngineExists()
        {
            var registry = CreateRegistry();
            var descriptors = registry.BuildDescriptors();
            Assert.All(descriptors, d => Assert.NotEqual(ProviderStatus.Available, d.Status));
        }

        [Fact]
        public void FsrProvider_ReportsAvailable_OnlyWhenEngineFolderExists()
        {
            var registry = CreateRegistry();
            var fsr = registry.BuildDescriptors().First(d => d.Id == "render.fsr-upscaler");
            Assert.Equal(ProviderStatus.NotInstalled, fsr.Status);

            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(_enginesRoot, "fsr"));
            var fsrAfter = CreateRegistry().BuildDescriptors().First(d => d.Id == "render.fsr-upscaler");
            Assert.Equal(ProviderStatus.Available, fsrAfter.Status);
        }

        [Fact]
        public void StatusText_UsesFriendlyNames()
        {
            var descriptor = new ProviderDescriptor { Status = ProviderStatus.NotInstalled };
            Assert.Equal("Not Installed", descriptor.StatusText);
            descriptor.Status = ProviderStatus.UnsupportedHardware;
            Assert.Equal("Unsupported Hardware", descriptor.StatusText);
            descriptor.Status = ProviderStatus.NotImplemented;
            Assert.Equal("Not Implemented", descriptor.StatusText);
        }

        [Fact]
        public void RuntimeBridge_CannotRunExecutables_InV01()
        {
            var registry = CreateRegistry();
            var runtime = registry.Providers.OfType<IGameRuntime>().Single();
            Assert.False(runtime.CanRunExecutable(@"C:\Games\game.exe"));
        }

        [Fact]
        public void EveryProvider_HasPlannedTarget_AndDetail()
        {
            var registry = CreateRegistry();
            var descriptors = registry.BuildDescriptors();
            Assert.All(descriptors, d =>
            {
                Assert.False(string.IsNullOrWhiteSpace(d.PlannedTarget));
                Assert.False(string.IsNullOrWhiteSpace(d.StatusDetail));
                Assert.False(string.IsNullOrWhiteSpace(d.Description));
            });
        }
    }
}
