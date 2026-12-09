# MANJAR XBRIDGE - Controller, Keyboard and Mouse

v0.3.0 is controller-first without ever abandoning keyboard and mouse. Controller
support uses the documented Windows **XInput** API (Microsoft's "Getting Started
With XInput"), loaded from `xinput1_4.dll` (falling back to `xinput1_3.dll` /
`xinput9_1_0.dll`) via `LoadLibrary`/`GetProcAddress` - no global input hooks, no
driver installs, no administrator rights.

## 1. Controller mappings (default)

| Input | Action |
| --- | --- |
| D-pad / Left stick | Move focus (up / down / left / right) |
| A | Select / invoke focused control |
| B | Back (close overlay, or return to HOME) |
| X | Context action (reserved, soft cue) |
| Y | Quick settings (opens/closes Control Center) |
| Start (Menu) | Control Center |
| View/Back button | Back |

All mappings live in `ControllerInputMapper` (ManjarXBridge.Core.Input) and are
configurable in `Settings > Console experience`:

- `ControllerRepeatDelayMs` (default 350) - delay before a held direction repeats.
- `ControllerRepeatRateMs` (default 170) - repeat speed afterwards.
- `ControllerVibrationEnabled` (default on) - short rumble on selection when the
  controller supports it (`XInputSetState`, 120 ms pulse, zeroed afterwards).

Left-stick directions use the documented `XINPUT_GAMEPAD_LEFT_THUMB_DEADZONE`
(784) and dominant-axis logic; held directions repeat after the configured delay.

## 2. Keyboard mappings

| Key | Action |
| --- | --- |
| Arrow keys | Move focus |
| Enter | Select |
| Escape | Back / close Control Center |
| F11 | Toggle console (fullscreen) mode |

## 3. Connection handling

- `ControllerService` polls XInput at 30 Hz on the UI dispatcher (priority Input).
- Connection and disconnection events update the top-bar chip and the Control
  Center tile; a disconnect also clears hold-repeat state.
- **While a game is running, controller polling pauses entirely** - MANJAR never
  competes with the game for input and never intercepts controller input globally.
  Input only has an effect while the MANJAR window is active.

## 4. No-hook guarantee

MANJAR reads controller state only to move its own internal focus. It does not
register global hooks, does not remap system input, and stops reading input as soon
as the game process starts. The game always owns the controller.

## 5. Testing

The pure mapping layer is fully unit-tested in `ControllerMapperTests`:
D-pad edge detection, hold-repeat timing, face-button mapping, stick deadzone and
dominance, repeat behavior, reset semantics and first-frame handling.
