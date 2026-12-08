# Building

## Prerequisites

- .NET SDK 8.0 or newer (the build restores the official .NET Framework 4.8.1 reference assemblies from NuGet, so no Visual Studio or Windows is strictly required to compile).
- For running: Windows 10 22H2 x64 / Windows 11 x64 with .NET Framework 4.8 runtime.
- Optional: Visual Studio 2022 (open `ManjarXBridge.sln`).

## Command line

```bash
# restore + build everything (Debug)
dotnet build ManjarXBridge.sln

# release build (what ships)
dotnet build ManjarXBridge.sln -c Release

# run the unit tests
dotnet test tests/ManjarXBridge.Tests -c Release
```

The WPF executable is produced at:

```
src/ManjarXBridge.App/bin/Release/net481/ManjarXBridge.App.exe
```

`PlatformTarget` is x64. The build works on Linux/macOS CI for compile/test verification; running the GUI still requires Windows.

## Packaging a release layout

Copy the contents of `src/ManjarXBridge.App/bin/Release/net481/` into `dist/ManjarXBridge-v0.1.0-win-x64/` together with `README.md`, `docs/` and `examples/`. The GitHub Actions workflow `release.yml` does exactly this and attaches `ManjarXBridge-v0.1.0-win-x64.zip` to the release when a `v*` tag is pushed.

## CI

- `ci.yml` — on every push/PR: builds the whole solution (Release) and runs the test suite on a Windows runner.
- `release.yml` — on tags `v*`: builds, tests, smoke-launches the exe for 8 seconds (fails the release if it exits immediately), packages the dist folder and publishes the GitHub Release with the ZIP asset.

## Regenerating brand assets

`tools/make-assets.py` (Python + Pillow) regenerates `assets/icons/app.ico` and `assets/branding/logo-*.png`.
