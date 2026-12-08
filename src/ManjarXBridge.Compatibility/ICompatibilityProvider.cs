using System.Collections.Generic;

namespace ManjarXBridge.Compatibility
{
    /// <summary>Base contract for every future compatibility / rendering engine provider.</summary>
    public interface ICompatibilityProvider
    {
        string Id { get; }
        string DisplayName { get; }
        string Category { get; }
        string Description { get; }
        ProviderStatus Status { get; }
        /// <summary>Human-readable explanation of why this status was reported.</summary>
        string StatusDetail { get; }
        /// <summary>Target version in the roadmap where this provider is planned to become real.</summary>
        string PlannedTarget { get; }
    }

    /// <summary>
    /// A pluggable game runtime. Future versions can host third-party compatibility runtimes
    /// (kept out-of-process and out-of-repo from this launcher) behind this interface.
    /// </summary>
    public interface IGameRuntime : ICompatibilityProvider
    {
        /// <summary>True when this runtime can take responsibility for running the given executable.</summary>
        bool CanRunExecutable(string executablePath);
    }

    /// <summary>GPU-specific compatibility shims (driver workarounds, low-end rendering paths).</summary>
    public interface IGPUCompatibilityProvider : ICompatibilityProvider
    {
        string TargetGpuFamily { get; }
    }

    /// <summary>Translates shaders between API families (e.g. DX->Vulkan style translation layers).</summary>
    public interface IShaderTranslationProvider : ICompatibilityProvider
    {
        string SourceApi { get; }
        string TargetApi { get; }
    }

    /// <summary>Mesh/vertex shader emulation for GPUs without hardware mesh shaders.</summary>
    public interface IMeshShaderEmulationProvider : ICompatibilityProvider
    {
        string TargetGpuFamily { get; }
    }

    /// <summary>Upscaler provider (e.g. FidelityFX Super Resolution family).</summary>
    public interface IUpscalerProvider : ICompatibilityProvider
    {
        IReadOnlyList<string> SupportedModes { get; }
    }

    /// <summary>Frame generation provider.</summary>
    public interface IFrameGenerationProvider : ICompatibilityProvider
    {
        IReadOnlyList<string> SupportedModes { get; }
    }
}
