# Architecture

MANJAR XBRIDGE is a modular .NET Framework 4.8.1 WPF application following MVVM. Each module is a separate assembly with a narrow responsibility; the UI layer references the others, the others never reference the UI.

```
┌──────────────────────────────────────────────────────────┐
│                       ManjarXBridge.App                  │
│   WPF UI (MVVM): views, view models, services, themes    │
│   Composition root: Bootstrap/ServiceHub                 │
└───────┬──────────┬───────────┬───────────┬──────────────┘
        │          │           │           │
┌───────▼───┐ ┌────▼─────┐ ┌───▼──────┐ ┌──▼──────────────┐
│ Hardware  │ │ Game     │ │ Compat-  │ │ Configuration   │
│ (WMI)     │ │ Launcher │ │ ibility  │ │ (JSON + backups)│
└───────┬───┘ └────┬─────┘ └───┬──────┘ └──┬──────────────┘
        │          │           │           │
┌───────▼──────────▼───────────▼───────────▼──────────────┐
│                    ManjarXBridge.Core                    │
│   Models, interfaces, DetectedValue<T>, MVVM primitives  │
└───────┬──────────────────────────────────────┬──────────┘
        │                                      │
┌───────▼──────────┐                ┌──────────▼─────────┐
│ ManjarXBridge.   │                │ ManjarXBridge.     │
│ Logging          │                │ Configuration      │
└──────────────────┘                └────────────────────┘
```

## Core (ManjarXBridge.Core)

Framework-agnostic models and contracts:

- `DetectedValue<T>` — every hardware value is wrapped with `HasValue`, `Source` and `ConfidenceLevel`. Unknown values are never fabricated; the UI renders `Unknown`.
- `HardwareSnapshot` / `CpuInfo` / `GpuInfo` / `MemoryInfo` / `OsInfo` / `DriveEntry` — the detection result model (list-based GPU support for multi-adapter systems).
- `IGameLaunchService`, `LaunchOutcome`, `GameProcessStatus` — the launch contract.
- `IHardwareDetectionService`, `ISystemMetricsService` — detection and live telemetry contracts.
- `PerformanceProfileCatalog` — the four profile definitions with `AppliesSystemChanges = false` in v0.1.
- `ObservableObject`, `RelayCommand`, `AsyncRelayCommand` — MVVM primitives (no external MVVM library).

## Hardware (ManjarXBridge.Hardware)

`WmiHardwareDetectionService` runs isolated WMI queries (`Win32_Processor`, `Win32_VideoController`, `Win32_ComputerSystem`, `Win32_OperatingSystem`, `Win32_LogicalDisk`). Design rules:

1. **Every query is individually guarded** — a failing section produces an entry in `HardwareSnapshot.Errors`, not a crash.
2. **VRAM resolution is layered**: registry QWORD (`HardwareInformation.qwMemorySize` under the display class key) first — medium confidence, not capped at 4 GB — then WMI `AdapterRAM` as fallback, flagged low confidence when the value is near the uint32 ceiling.
3. **Live metrics** (`SystemMetricsService`) read CPU and RAM performance counters; GPU utilization/VRAM usage are only read when the `GPU Engine` / `GPU Adapter Memory` counter categories exist, otherwise the sample stays null.

## GameLauncher (ManjarXBridge.GameLauncher)

`ProcessLaunchService` starts the registered executable with `Process.Start` (ShellExecute), validates the entry first, refuses double-launches, tracks the process and raises `GameStarted` / `GameExited`. `LaunchErrorMapper` turns `Win32Exception` codes into human messages. `IconExtractor` reads (never writes) the executable's associated icon and saves a PNG copy. No injection, no patching, no process manipulation.

## Compatibility (ManjarXBridge.Compatibility)

The six provider interfaces (`IGameRuntime`, `IGPUCompatibilityProvider`, `IShaderTranslationProvider`, `IMeshShaderEmulationProvider`, `IUpscalerProvider`, `IFrameGenerationProvider`) plus `CompatibilityRegistry`. v0.1 ships honest placeholder providers:

- The FSR upscaler reports `Not Installed` unless a real `engines/fsr` folder exists under the configured engines root — and `Available` only then. That availability check is real, not simulated.
- Everything else reports `Not Implemented` with an explicit `StatusDetail` and roadmap target.

Future engines integrate by registering providers in the registry; third-party runtime code stays out-of-process and out-of-repo from the launcher.

## Configuration (ManjarXBridge.Configuration)

`SettingsStore` persists camelCase JSON to `%LocalAppData%\ManjarXBridge\config\settings.json` with:

- **Atomic writes** (temp file + `File.Replace`).
- **Automatic backups** (`config/backups/settings-backup-*.json`, newest 10 kept) before every modification.
- **Corruption recovery**: invalid JSON is quarantined as `settings.corrupt-<timestamp>.json` and defaults are returned.
- Versioned migrations (`SettingsMigrator`) for forward compatibility.

## Logging (ManjarXBridge.Logging)

`Logger` fans out to a rotating file sink (`logs/launcher.log`, 2 MB, 10 archives) and an in-memory ring buffer (UI tail). `LogSanitizer` redacts credential-shaped strings before any write. Subscribers get a `Emitted` event for live view.

## App (ManjarXBridge.App)

MVVM with ViewModel-first navigation (`NavigationService` caches view models per page). The composition root (`ServiceHub`) wires everything manually — no DI container dependency. Theme system: three palette dictionaries + four accent dictionaries swapped at runtime by `ThemeService`; all brushes resolve from resource keys (`Bg0Brush`, `AccentBrush`, ...) so palettes stay swappable. `WindowChrome` provides the custom dark chrome with working caption buttons; the sidebar collapses below 980 px via `IsCompact`.

Global exception handling: `DispatcherUnhandledException`, `AppDomain.UnhandledException` and `TaskScheduler.UnobservedTaskException` all log and surface a friendly dialog instead of crashing.

## Testing

`ManjarXBridge.Tests` (xUnit, multi-targeted to run on .NET 8 tooling) covers settings persistence (round-trip, backup, corruption, restore), logging (rotation, sanitizer, ring buffer), compatibility honesty (no provider claims `Available` without the engine on disk), and core model behavior. CI builds the WPF solution on a Windows runner and smoke-launches the built exe.

## v0.3.0 console experience layer

- **NEBULA PULSE design system** - token dictionaries only: `Palette.Nebula`
  (default palette), `DesignTokens.xaml` (spacing/radius/easing), `Motion.Normal`
  + `Motion.Reduced` (every animation duration as `Anim.*` resources). All
  storyboards bind durations via `{DynamicResource}`, so `Motion.Apply()` swaps
  one dictionary and Reduce Motion re-targets the whole application.
- **Console shell** (`MainWindow.xaml`) - top bar, horizontal section carousel,
  page host, status rail and the Control Center overlay. The shell owns
  animations, sounds and input routing; pages stay pure MVVM content.
- **Audio engine** (`AudioService`) - WPF MediaPlayer pool (3 instances per
  sound, round-robin, debounced via `AudioPolicy` in ManjarXBridge.Configuration),
  plus an optional seamless ambient loop. `AudioPolicy` volume/mute/debounce
  rules are pure and unit-tested.
- **Controller engine** - `ControllerInputMapper` (ManjarXBridge.Core.Input, pure,
  tested) + `ControllerService` (App) which loads XInput 1.4/1.3/9.1.0 via
  LoadLibrary, polls at 30 Hz and raises `ControllerAction`s. No global hooks;
  polling pauses while a game runs.
- **Runtime intelligence** - `RuntimeCapabilityMatrix` (GtaSupport, pure, tested)
  evaluates Old Wolf / LARP against the classified GPU generation. Verdicts and
  quotes are sourced in docs/LARP-COMPATIBILITY-RESEARCH.md.
- **Live charts** - `LiveSeriesChart`, a lightweight WPF FrameworkElement
  (StreamGeometry polyline) fed by real metric history; no chart libraries.
- **Memory health** - `MemoryHealthIndicator` (GtaSupport, pure, tested) maps
  kernel facts to Healthy / Caution / Critical for the hero banner.

Settings gain `AudioSettings` and `ExperienceSettings` (settings version 3,
migrated defensively from v1/v2 without loss).
