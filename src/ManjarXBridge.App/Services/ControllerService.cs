using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.Configuration;
using ManjarXBridge.Core.Input;
using ManjarXBridge.Logging;

namespace ManjarXBridge.App.Services
{
    /// <summary>
    /// XInput loading + state reads. Tries xinput1_4.dll, then 1_3, then 9_1_0
    /// through LoadLibrary/GetProcAddress so a missing DLL never throws inside a
    /// DllImport. All documented Win32 XInput API surface (see Microsoft
    /// "Getting Started With XInput").
    /// </summary>
    public static class XInputNative
    {
        // XInput button masks (WinUser.h / xinput.h documented constants).
        public const ushort DPadUp = 0x0001;
        public const ushort DPadDown = 0x0002;
        public const ushort DPadLeft = 0x0004;
        public const ushort DPadRight = 0x0008;
        public const ushort Start = 0x0010;
        public const ushort Back = 0x0020;
        public const ushort LeftThumb = 0x0040;
        public const ushort RightThumb = 0x0080;
        public const ushort LeftShoulder = 0x0100;
        public const ushort RightShoulder = 0x0200;
        public const ushort A = 0x1000;
        public const ushort B = 0x2000;
        public const ushort X = 0x4000;
        public const ushort Y = 0x8000;
        public const short LeftThumbDeadzone = 784;

        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_VIBRATION
        {
            public ushort LeftMotorSpeed;
            public ushort RightMotorSpeed;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string lpFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string lpProcName);

        [DllImport("kernel32.dll")]
        private static extern bool FreeLibrary(IntPtr hModule);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetStateDelegate(int dwUserIndex, ref XInputStateRaw pState);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetStateDelegate(int dwUserIndex, ref XINPUT_VIBRATION pVibration);

        private static IntPtr _module;
        private static GetStateDelegate _getState;
        private static SetStateDelegate _setState;
        private static string _loadedFrom;

        /// <summary>Attempts to load an XInput DLL. Returns false when none exists (no controller support).</summary>
        public static bool TryLoad(out string loadedDll)
        {
            loadedDll = null;
            if (_getState != null)
            {
                loadedDll = _loadedFrom;
                return true;
            }

            foreach (var dll in new[] { "xinput1_4.dll", "xinput1_3.dll", "xinput9_1_0.dll" })
            {
                try
                {
                    var module = LoadLibrary(dll);
                    if (module == IntPtr.Zero) continue;

                    var getStatePtr = GetProcAddress(module, "XInputGetState");
                    var setStatePtr = GetProcAddress(module, "XInputSetState");
                    if (getStatePtr == IntPtr.Zero || setStatePtr == IntPtr.Zero)
                    {
                        FreeLibrary(module);
                        continue;
                    }

                    _module = module;
                    _getState = (GetStateDelegate)Marshal.GetDelegateForFunctionPointer(getStatePtr, typeof(GetStateDelegate));
                    _setState = (SetStateDelegate)Marshal.GetDelegateForFunctionPointer(setStatePtr, typeof(SetStateDelegate));
                    _loadedFrom = dll;
                    loadedDll = dll;
                    return true;
                }
                catch
                {
                    // Try the next DLL.
                }
            }
            return false;
        }

        /// <summary>Returns 0 (ERROR_SUCCESS) on success; nonzero when disconnected or unavailable.</summary>
        public static int GetState(int userIndex, ref XInputStateRaw state)
        {
            if (_getState == null) return 1168; // no support loaded: report "not found"
            return _getState(userIndex, ref state);
        }

        /// <summary>Short rumble pulse; silently ignored when unsupported.</summary>
        public static void Pulse(int userIndex, ushort left, ushort right)
        {
            if (_setState == null) return;
            var vib = new XINPUT_VIBRATION { LeftMotorSpeed = left, RightMotorSpeed = right };
            try { _setState(userIndex, ref vib); } catch { }
        }
    }

    /// <summary>
    /// Polls XInput on a low-frequency UI dispatcher timer (30 Hz) and raises
    /// console actions. MANJAR never registers global hooks and pauses all
    /// polling while a game is running so input can never interfere with play.
    /// </summary>
    public sealed class ControllerService : IDisposable
    {
        private readonly ILogger _logger;
        private readonly ControllerInputMapper _mapper = new ControllerInputMapper();
        private System.Windows.Threading.DispatcherTimer _timer;
        private bool _available;
        private bool _wasConnected;
        private bool _paused;

        public bool IsConnected { get; private set; }
        public string ControllerDescription { get; private set; } = "No controller detected";
        public bool VibrationEnabled { get; set; } = true;

        public event Action<ControllerAction> ActionPressed;
        public event Action<bool> ConnectionChanged;

        public ControllerService(ILogger logger)
        {
            _logger = logger;
        }

        /// <summary>Loads XInput and starts polling. Safe to call once at startup.</summary>
        public void Start()
        {
            if (_timer != null) return;

            string dll;
            _available = XInputNative.TryLoad(out dll);
            if (!_available)
            {
                ControllerDescription = "XInput not available";
                _logger?.Info("controller", "XInput could not be loaded; keyboard and mouse remain the controls.");
                return;
            }
            ControllerDescription = "Xbox-compatible controller (XInput, " + dll + ")";
            _logger?.Info("controller", "XInput loaded from " + dll + ".");

            _mapper.Configure(ServiceHub.Settings.Current.Experience.ControllerRepeatDelayMs,
                ServiceHub.Settings.Current.Experience.ControllerRepeatRateMs);
            VibrationEnabled = ServiceHub.Settings.Current.Experience.ControllerVibrationEnabled;

            _timer = new System.Windows.Threading.DispatcherTimer(
                System.Windows.Threading.DispatcherPriority.Input)
            {
                Interval = TimeSpan.FromMilliseconds(33)
            };
            _timer.Tick += (s, e) => Poll();
            _timer.Start();
        }

        /// <summary>Stops polling while the game runs (never intercepts input during play).</summary>
        public void Pause()
        {
            _paused = true;
        }

        public void Resume()
        {
            _paused = false;
        }

        private void Poll()
        {
            if (_paused || !_available) return;

            var state = XInputStateRaw.Empty;
            var result = XInputNative.GetState(0, ref state);
            var connected = result == 0;

            if (connected != _wasConnected)
            {
                IsConnected = connected;
                _wasConnected = connected;
                ConnectionChanged?.Invoke(connected);
                _logger?.Info("controller", connected ? "Controller connected." : "Controller disconnected.");
                if (!connected)
                {
                    _mapper.Reset();
                }
            }

            if (!connected) return;

            var now = DateTime.UtcNow;
            var actions = _mapper.Update(state, now);
            foreach (var action in actions)
            {
                if (action == ControllerAction.None) continue;
                ActionPressed?.Invoke(action);
            }
        }

        /// <summary>Short rumble on selection when vibration is enabled.</summary>
        public void PulseSelection()
        {
            if (!_available || !VibrationEnabled || !IsConnected) return;
            XInputNative.Pulse(0, 14000, 8000);
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            t.Tick += (s, e) =>
            {
                t.Stop();
                XInputNative.Pulse(0, 0, 0);
            };
            t.Start();
        }

        public void Dispose()
        {
            _timer?.Stop();
            _timer = null;
        }
    }
}
