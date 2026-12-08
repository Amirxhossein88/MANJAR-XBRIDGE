# Known limitations (v0.1.0)

This list exists so the launcher never lies to you. Every item here is planned work, not a hidden failure.

## Compatibility & rendering

- **No compatibility or rendering engine is implemented yet.** The Compatibility page shows the real interfaces and statuses; no provider claims `Available` unless an engine folder is genuinely detected on disk.
- The FSR upscaler provider reports `Not Installed` by design — no FSR runtime ships with this release. Dropping a supported runtime under `engines\fsr` flips the status to `Available` (availability check only; v0.1 does not drive games through it).
- Xbox compatibility runtimes, shader translation, mesh shader emulation (AMD Polaris), frame generation and low-end rendering paths are roadmap items (see `docs/COMPATIBILITY-ROADMAP.md`).

## Performance

- Performance profiles (Low-End / Balanced / Performance / Custom) are **definitions and saved configuration only**. They do not change Windows settings, services, drivers or game behavior.
- GPU utilization and VRAM usage rely on the Windows `GPU Engine` / `GPU Adapter Memory` performance counters. On systems where these are missing (or when no app is using the GPU) the values show `Not available` instead of a fabricated number.
- GPU utilization is an aggregate of per-engine counters capped at 100% — it is approximate by nature, and the UI says so.

## Hardware detection

- WMI `Win32_VideoController.AdapterRAM` is a 32-bit value; large cards can report capped sizes. The launcher prefers the registry QWORD fallback and marks such values with `Low` confidence.
- Driver date parsing depends on drivers exposing a standard WMI datetime; some exotic drivers report nothing (shown as `Unknown`).
- Multiple GPUs are supported and listed; "the GPU" in the UI means the first enumerated adapter.
- CPU utilization needs the classic `Processor` performance counter; exotic system monitoring configurations can make it unavailable.

## Launcher

- The launcher starts executables registered by the user. It does not download games, patch binaries, bypass DRM, or interact with anti-cheat systems.
- Games started through other means (Steam, Epic, shortcuts) are only detected by executable path when they match a registered game's path.
- UWP/Store games (`.appx` targets) are not supported by the file-based launcher yet.

## UI

- Window chrome is custom-drawn; on Windows 10 corners are square (Windows 11 rounds them natively).
- Themes and accents are the v0.1 preset set; there is no custom color editor yet.

## Platform

- Targets .NET Framework 4.8.1 (x64). ARM64 Windows is not a supported target in this release.
