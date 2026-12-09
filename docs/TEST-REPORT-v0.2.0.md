# MANJAR XBRIDGE v0.2.0 — Test Report

Date: 2026-12-09 (build date)
Toolchain: .NET SDK 8.0.428 (Release, x64 target), targeting .NET Framework 4.8.1
Scope: full solution build, unit test suite, binary verification.
CI: `.github/workflows/ci.yml` + `release.yml` run the same build, tests and a
Windows smoke-launch (window-class dialog detection + launcher.log scan) when
the repository is pushed by the maintainer.

## Result summary

| Check | Result |
| --- | --- |
| Solution build (Release, net481, x64) | **Build succeeded, 0 warnings, 0 errors** |
| Unit tests (xUnit, net8.0 runner) | **77/77 passed, 0 failed, 0 skipped** |
| Binary verification | PE machine 0x8664 (x64), .NET metadata (BSJB), WPF BAML present |
| GPU utilization fix | engtype_3D instance aggregation + periodic refresh implemented; regression covered by design review + diagnostics logging |
| VRAM usage fix | adapter-level `luid_*` instances used; per-process rows excluded |

## Test coverage by spec section 13

| Required area | Tests | Where |
| --- | --- | --- |
| Runtime version detection | `OldWolfVersionTests` (10 cases: v-prefix, 4-part hotfixes, invalid input, numeric comparison) | `GtaSupportTests.cs` |
| Runtime download verification | `Sha256VerificationTests` (digest match/mismatch/refusals) | `GtaSupportTests.cs` |
| Release metadata parsing | asset + digest extraction from GitHub JSON, release-notes body digest fallback | `GtaSupportTests.cs` |
| Safe archive extraction | `SafeExtractionTests` (normal entries, `../` traversal blocked, absolute/drive paths rejected, license preservation) | `GtaSupportTests.cs` |
| Game executable detection | `GtaGameValidatorTests` (found / missing / folder missing / empty selection; mandatory vs informational checks) | `GtaSupportTests.cs` |
| RX 580 hardware identification | `PolarisCatalogTests` (RX 580 by PCI id, RX 590 + GME, RX 570/550, NVIDIA/Intel rejection, mesh-shader capability never invented) | `GtaSupportTests.cs` |
| 16 GB memory warnings | `MemoryAdvisorTests` (16 GB experimental warning, commit-limit target, no-page-file danger, headroom danger, 32 GB comfort, invalid status) | `GtaSupportTests.cs` |
| Page file detection | page file findings + advisor notes (system-managed, SSD guidance, 40 GB combined rule) | `GtaSupportTests.cs` |
| Settings persistence | `GtaSettingsPersistenceTests` (v0.2 sections round-trip, v1 -> v2 migration without loss) | `GtaSupportTests.cs` |
| Benchmark data validation | `BenchmarkStatisticsTests` (average/1% low/p99, empty/invalid inputs, 1% low < average) | `BenchmarkTests.cs` |
| Real FPS vs generated FPS | `RealVsDisplayedFpsTests` (FrameType separation 10 real vs 30 displayed, classic captures, missing display info stays null, column mapping, CSV quoting) | `BenchmarkTests.cs` |
| Benchmark profiles | `BenchmarkProfileTests` (three required profiles, positive warm-up) | `BenchmarkTests.cs` |
| Pre-existing suites | Compatibility, Core models, Logger, Settings store (29 tests) | existing files |

## Test run output

```
Build succeeded.
Passed!  - Failed:     0, Passed:    77, Skipped:     0, Total:    77
```

## What is NOT covered by this report (honesty notes)

- No RX 580 hardware was available in this environment. Hardware-dependent code
  paths (WMI queries, performance counters, GlobalMemoryStatusEx, ETW capture)
  are exercised on Windows at runtime and in CI smoke tests, but no real RX 580
  gameplay benchmark was performed and none is claimed.
- No fabricated gameplay numbers exist anywhere in the product or docs. The
  only FPS example quoted (11.4 real -> ~32 displayed at 3X) is cited verbatim
  from the upstream Old Wolf v0.3.1 release notes.
- Windows smoke-launch (CI) validates startup on a clean Windows runner: the
  process must stay alive 10 s with a real main window, no dialog-class window
  may appear, and launcher.log must contain no startup failures.
