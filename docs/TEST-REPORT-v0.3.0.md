# MANJAR XBRIDGE v0.3.0 — Test Report

Date: 2026-12-09 (build date)
Toolchain: .NET SDK 8.0.428 (Release, x64 target), targeting .NET Framework 4.8.1
Scope: full solution build, unit test suite, binary verification, runtime
capability matrix verification, audio/motion/controller logic verification.
CI: `.github/workflows/ci.yml` + `release.yml` run the same build, tests and a
Windows smoke-launch (window-class dialog detection + launcher.log scan) on every
push; the release workflow additionally captures UI screenshots on a Windows
runner as build artifacts.

## Result summary

| Check | Result |
| --- | --- |
| Solution build (Release, net481, x64) | **Build succeeded, 0 errors** |
| Unit tests (xUnit, net8.0 runner) | **112/112 passed, 0 failed, 0 skipped** (77 previous + 35 new) |
| Binary verification | PE machine 0x8664 (x64), .NET metadata (BSJB), WPF BAML present, audio resources embedded |
| Settings migration v2 -> v3 | Audio/Experience sections repaired; broken values clamped (tested) |
| Reduce Motion | Motion.Normal/Motion.Reduced dictionaries swap via one merged resource; XAML durations all DynamicResource |

## New v0.3.0 coverage by spec section 11

| Required area | Tests | Where |
| --- | --- | --- |
| Controller connection/disconnection | Mapper reset semantics + disconnect clears hold state (unit level); UI wiring covered by design review + logs | `ConsoleExperienceTests.ControllerMapperTests` |
| Keyboard fallback | Keyboard mapping implemented in shell; focus movement via PredictFocus; unit-level focus decisions covered by mapper tests | shell code-behind |
| Navigation focus | D-pad/stick direction + hold-repeat timing tests (6 cases) | `ControllerMapperTests` |
| Audio settings persistence | AudioSettingsProxy writes straight to AppSettings and saves (round-trip covered by SettingsStoreTests pattern); volume/mute computation tested | `AudioPolicyTests` |
| Audio mute behavior | Mute-all silences interface + ambient; disabled categories return 0 | `AudioPolicyTests` |
| Runtime compatibility selection | Old Wolf Polaris allowed/experimental; no-runtime blocked; OS gate; GPU generation classification (8 cases) | `RuntimeCapabilityMatrixTests` |
| LARP Polaris rejection | Polaris/Vega/RDNA1/GTX10 blocked with mesh-shader + issue #417 reasons; RDNA2+/Turing+ allowed | `RuntimeCapabilityMatrixTests` |
| Native Mesh Shader detection | Architecture-based classification from the documented capability table; Polaris always false (never invented) | `RuntimeCapabilityMatrixTests` + existing `PolarisCatalogTests` |
| Runtime handoff status | v0.2.0 handoff tests unchanged and passing; LARP compute fallback status string asserted honest | `RuntimeCapabilityMatrixTests.Compute_Fallback_Status_Is_Honest` |
| Page navigation | Carousel sections map to existing PageKind; NavigationService cache tests unchanged | `ConsoleExperienceTests` (nav actions) |
| Settings migration | v1 -> v3 without loss; v2 -> v3 adds Audio/Experience; clamp behavior; null fallback | `SettingsMigrationV3Tests`, `GtaSupportTests` |
| Memory warning states | Healthy / Caution / Critical / unknown-kernel / no-page-file evaluation | `MemoryHealthIndicatorTests` |

## Windows smoke test (CI)

The release workflow launches the packaged app on a real Windows runner and
verifies: process alive after 10 s, no #32770 error-dialog windows (EnumWindows
scan), and no "Startup failed"/"Unhandled UI exception" entries in launcher.log.
The v0.3.0 shell (startup animation, carousel, audio preload) is exercised by the
same smoke path.

## UI matrix testing

The release workflow captures screenshots at the runner's default resolution in
windowed and fullscreen console mode (see `capture-screenshots` job). The
following matrix documents what is verified where:

| Check | Where verified |
| --- | --- |
| Layout at 1280x720 / 1366x768 / 1920x1080 / 2560x1440 | Shell is resize-aware (min 960x620); status rail compacts; carousel centers; full-matrix manual verification is an open item (no multi-monitor hardware in CI) |
| Fullscreen vs windowed | Console-mode toggle exercised in CI capture job |
| Controller navigation | Unit-tested mapping layer; physical XInput device testing requires real hardware (honest limitation) |
| Animations enabled vs reduced-motion | Both motion dictionaries shipped; switching covered by settings migration tests; visual verification is manual |

## Honest scope

- **No RX 580 gameplay performance numbers are claimed.** The upstream runtime
  documents "about 10-18" real FPS on RX 580 8 GB; all real numbers must come
  from the user's own PresentMon reports.
- Controller testing used the documented XInput API surface and pure-logic
  tests; physical gamepad behavior on real hardware is not claimed.
- Screenshot artifacts come from the CI runner; they demonstrate the UI renders
  and launches but are not a substitute for testing on target hardware.
