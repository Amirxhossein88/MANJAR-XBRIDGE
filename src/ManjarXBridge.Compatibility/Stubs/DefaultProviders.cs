using System.Collections.Generic;
using System.IO;
using ManjarXBridge.Logging;

namespace ManjarXBridge.Compatibility.Stubs
{
    /// <summary>
    /// v0.1 provider set. These are honest architecture placeholders: they expose the real
    /// interfaces future engines will implement and report their true status. No stub ever
    /// pretends to translate shaders, upscale frames or generate frames.
    /// </summary>
    public static class DefaultProviders
    {
        public static List<ICompatibilityProvider> CreateAll(ILogger logger, IEngineLocator engines)
        {
            return new List<ICompatibilityProvider>
            {
                new RuntimeBridgeProvider(logger),
                new ShaderTranslationProvider(logger),
                new MeshShaderEmulationProvider(logger),
                new FsrUpscalerProvider(logger, engines),
                new FrameGenerationProvider(logger),
                new LowEndGpuRenderingPathProvider(logger)
            };
        }
    }

    public sealed class RuntimeBridgeProvider : IGameRuntime
    {
        private readonly ILogger _logger;
        public RuntimeBridgeProvider(ILogger logger) { _logger = logger; }

        public string Id => "core.runtime-bridge";
        public string DisplayName => "Runtime Bridge";
        public string Category => "Game Runtime";
        public string Description => "Hosting layer for external compatibility runtimes. Future versions will run third-party engines out-of-process behind the IGameRuntime interface, without the launcher touching game files.";
        public ProviderStatus Status => ProviderStatus.NotImplemented;
        public string StatusDetail => "Interface and hosting architecture only in this version. No runtime is bundled or active.";
        public string PlannedTarget => "v0.3+";
        public bool CanRunExecutable(string executablePath) => false;
    }

    public sealed class ShaderTranslationProvider : IShaderTranslationProvider
    {
        private readonly ILogger _logger;
        public ShaderTranslationProvider(ILogger logger) { _logger = logger; }

        public string Id => "render.shader-translation";
        public string DisplayName => "Shader Translation";
        public string Category => "Rendering";
        public string Description => "Translates shaders between API families so games built for one graphics stack can run on another. Any third-party translation layer will be integrated as a separate runtime, never bundled.";
        public ProviderStatus Status => ProviderStatus.NotImplemented;
        public string StatusDetail => "Not implemented in v0.1. No translation layer is present or active.";
        public string PlannedTarget => "v0.4+";
        public string SourceApi => "TBD";
        public string TargetApi => "TBD";
    }

    public sealed class MeshShaderEmulationProvider : IMeshShaderEmulationProvider
    {
        private readonly ILogger _logger;
        public MeshShaderEmulationProvider(ILogger logger) { _logger = logger; }

        public string Id => "render.mesh-shader-emulation";
        public string DisplayName => "Mesh Shader Emulation";
        public string Category => "Rendering";
        public string Description => "Emulates mesh shader pipelines on GPUs that lack hardware mesh shading, with AMD Polaris (GCN 4) as the primary target family.";
        public ProviderStatus Status => ProviderStatus.NotImplemented;
        public string StatusDetail => "Not implemented in v0.1. Requires a shader translation layer first.";
        public string PlannedTarget => "v0.5+";
        public string TargetGpuFamily => "AMD Polaris (GCN 4) - planned target";
    }

    public sealed class FsrUpscalerProvider : IUpscalerProvider
    {
        private readonly ILogger _logger;
        private readonly IEngineLocator _engines;
        public FsrUpscalerProvider(ILogger logger, IEngineLocator engines)
        {
            _logger = logger;
            _engines = engines;
        }

        public string Id => "render.fsr-upscaler";
        public string DisplayName => "Upscaler (FSR family)";
        public string Category => "Rendering";
        public string Description => "FidelityFX Super Resolution style upscaling to raise frame rates on low-end GPUs. The runtime is expected under engines/fsr and is reported as Available only when actually detected on disk.";
        public string PlannedTarget => "v0.2+";

        public ProviderStatus Status
        {
            get
            {
                if (_engines.IsEnginePresent("fsr"))
                {
                    return ProviderStatus.Available;
                }
                return ProviderStatus.NotInstalled;
            }
        }

        public string StatusDetail
        {
            get
            {
                var root = _engines.RootPath;
                if (!Directory.Exists(root))
                {
                    return "No engines root found at '" + root + "'. Drop a supported FSR runtime under engines\\fsr and restart to enable it.";
                }
                return _engines.IsEnginePresent("fsr")
                    ? "FSR runtime folder detected under '" + root + "'."
                    : "Engines root exists but no 'fsr' folder was found. Expected: " + Path.Combine(root, "fsr");
            }
        }

        public IReadOnlyList<string> SupportedModes { get; } = new[] { "Quality", "Balanced", "Performance" };
    }

    public sealed class FrameGenerationProvider : IFrameGenerationProvider
    {
        private readonly ILogger _logger;
        public FrameGenerationProvider(ILogger logger) { _logger = logger; }

        public string Id => "render.frame-generation";
        public string DisplayName => "Frame Generation";
        public string Category => "Rendering";
        public string Description => "Inserts generated frames to smooth perceived motion. Planned after upscaling, because frame generation without a solid upscale path hurts latency and stability.";
        public ProviderStatus Status => ProviderStatus.NotImplemented;
        public string StatusDetail => "Not implemented in v0.1. No frames are generated in this version.";
        public string PlannedTarget => "v0.6+";
        public IReadOnlyList<string> SupportedModes { get; } = new string[0];
    }

    public sealed class LowEndGpuRenderingPathProvider : IGPUCompatibilityProvider
    {
        private readonly ILogger _logger;
        public LowEndGpuRenderingPathProvider(ILogger logger) { _logger = logger; }

        public string Id => "gpu.low-end-rendering-paths";
        public string DisplayName => "Low-End GPU Rendering Paths";
        public string Category => "GPU Compatibility";
        public string Description => "GPU-specific rendering workarounds for older adapters (Polaris and similar). Will be implemented as hardware-detected, opt-in shims.";
        public ProviderStatus Status => ProviderStatus.NotImplemented;
        public string StatusDetail => "Not implemented in v0.1. Hardware detection groundwork lands first.";
        public string PlannedTarget => "v0.5+";
        public string TargetGpuFamily => "AMD Polaris / older GCN - planned";
    }
}
