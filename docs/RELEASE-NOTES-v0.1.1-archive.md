# MANJAR XBRIDGE v0.1.1 — Startup Hotfix

## What is this release?

A **hotfix release** for the v0.1.0 startup crash. Every feature, screen and
limitation described in the v0.1.0 notes is unchanged. If you downloaded
`ManjarXBridge-v0.1.0-win-x64.zip` and saw this error dialog when launching:

> MANJAR XBRIDGE failed to start.
> The invocation of the constructor on type 'ManjarXBridge.App.Controls.MetricBar'
> that matches the specified binding constraints threw an exception.

download this v0.1.1 package instead — the crash is fixed and the launcher now
starts normally. There are no other behavioral changes in this release.

## What was wrong

Two custom WPF controls (`MetricBar` on the Dashboard and Performance pages and
`StatusChip` in the status bar) overrode the `DefaultStyleKey` dependency
property metadata **inside their instance constructors**. WPF allows that
override to happen exactly once per type; the second `MetricBar` created during
the first dashboard render therefore threw, which aborted XAML parsing of the
main window and closed the launcher before any window could appear.

The bug never showed up at compile time — it only triggers at runtime on the
second construction of the control, which is why it slipped past the original
build verification.

## What was changed

- `MetricBar` and `StatusChip` now perform the metadata override in their
  **static constructors** (the WPF-canonical pattern), so every instance can be
  created safely, no matter how many the pages contain.
- The metric bar default fill color is now provided by the control's style
  (`DynamicResource AccentBrush`) instead of code: same look, but it now also
  follows live accent-theme switching in Settings.
- The release pipeline's Windows smoke-launch test (8-second real startup check)
  remains in place and guards this class of regression.
- Version strings bumped to 0.1.1.

## Download

1. Download `ManjarXBridge-v0.1.1-win-x64.zip` below.
2. Extract it anywhere (no installer needed, no admin rights required).
3. Run `ManjarXBridge.App.exe`.

Upgrading from the broken v0.1.0 build: simply delete the old extracted folder
and extract this one. Your settings, game library and logs under
`%LocalAppData%\ManjarXBridge` are kept and reused automatically.

## Honest scope reminder (unchanged)

v0.1.1 is still the **foundation release**: real hardware detection, a real
game library and launch engine, real live telemetry, and the provider
architecture that future compatibility modules (Xbox runtime, mesh shader
emulation, FSR, frame generation, shader translation) will plug into. It does
not yet include those modules, it does not modify any game, and it does not
disable anything in your operating system.
