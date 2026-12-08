# Compatibility roadmap

How MANJAR XBRIDGE evolves from "honest launcher" to a real compatibility layer. Every future integration passes through the provider interfaces that already exist in v0.1 — no rewrite required.

| Version | Deliverable | Interface | Status in v0.1 |
| --- | --- | --- | --- |
| v0.2+ | FidelityFX Super Resolution upscaling | `IUpscalerProvider` | `Not Installed` (real on-disk availability check) |
| v0.3+ | External game runtime hosting (e.g. Xbox compatibility runtimes) | `IGameRuntime` | `Not Implemented` |
| v0.4+ | Shader translation layer | `IShaderTranslationProvider` | `Not Implemented` |
| v0.5+ | Mesh shader emulation for AMD Polaris (GCN 4) | `IMeshShaderEmulationProvider` | `Not Implemented` |
| v0.5+ | Low-end GPU rendering paths | `IGPUCompatibilityProvider` | `Not Implemented` |
| v0.6+ | Frame generation | `IFrameGenerationProvider` | `Not Implemented` |

## Integration rules

1. **Verify before integrating.** Any third-party project is checked for: real, maintained repository; current status; build instructions that actually work; a license compatible with this project. No integration based on rumor.
2. **Keep third-party runtime code separate.** Engines live outside this repository, are downloaded to the user's `engines\` folder or built out-of-tree, and are hosted out-of-process wherever technically possible. The launcher talks to them through provider interfaces only.
3. **Never fake availability.** A provider reports `Available` only after a real, machine-local check (folder/registry/driver probe). `Not Implemented` means exactly that.
4. **Games stay untouched.** No binary patching, no DRM circumvention, no anti-cheat interaction.
5. **User decides.** Engine activation is explicit per-game configuration; nothing modifies the user's system silently.

## What v0.1 already prepares

- Six provider interfaces with stable contracts and a registry the UI renders directly.
- `DetectedValue<T>` with source + confidence — engine decisions (e.g. Polaris detection for mesh shader emulation) can rely on trustworthy hardware facts.
- Engines root folder + `IEngineLocator` availability probing.
- Performance profile plumbing that future engines will populate with real tunables (until then profiles are storage-only).
