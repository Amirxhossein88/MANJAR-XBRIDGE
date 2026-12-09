using System;
using System.Collections.Generic;

namespace ManjarXBridge.Core.Input
{
    /// <summary>Controller-driven console actions inside MANJAR (never global, never sent to the game).</summary>
    public enum ControllerAction
    {
        None,
        Left,
        Right,
        Up,
        Down,
        Select,
        Back,
        ContextAction,
        QuickSettings,
        ControlCenter
    }

    /// <summary>Raw XINPUT_STATE mirror (x64 layout).</summary>
    public struct XInputStateRaw
    {
        public int PacketNumber;
        public ushort WButtons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short ThumbLX;
        public short ThumbLY;
        public short ThumbRX;
        public short ThumbRY;

        public static readonly XInputStateRaw Empty = new XInputStateRaw();
    }

    /// <summary>
    /// Pure state machine that turns raw XInput frames into console actions:
    /// edges for buttons, deadzoned stick + d-pad directions with press-and-hold
    /// repeat. Fully unit-testable without any hardware. Lives in Core so the
    /// navigation logic stays separated from the WPF shell.
    /// </summary>
    public sealed class ControllerInputMapper
    {
        // XInput button masks (xinput.h documented constants).
        public const ushort DPadUp = 0x0001;
        public const ushort DPadDown = 0x0002;
        public const ushort DPadLeft = 0x0004;
        public const ushort DPadRight = 0x0008;
        public const ushort Start = 0x0010;
        public const ushort Back = 0x0020;
        public const ushort A = 0x1000;
        public const ushort B = 0x2000;
        public const ushort X = 0x4000;
        public const ushort Y = 0x8000;
        public const short LeftThumbDeadzone = 784;

        private ushort _previousButtons;
        private bool _hadPrevious;
        private readonly Dictionary<ushort, DateTime> _nextDpadRepeat = new Dictionary<ushort, DateTime>();

        /// <summary>Initial delay before a held direction repeats (ms).</summary>
        public int RepeatDelayMs { get; set; } = 350;
        /// <summary>Repeat rate for a held direction (ms).</summary>
        public int RepeatRateMs { get; set; } = 170;
        /// <summary>Whether any controller packet was ever seen.</summary>
        public bool SeenPackets { get; private set; }
        public int LastPacketNumber { get; private set; }

        private ControllerAction _stickDirection;
        private DateTime _stickNextRepeat;

        public void Configure(int repeatDelayMs, int repeatRateMs)
        {
            RepeatDelayMs = repeatDelayMs;
            RepeatRateMs = repeatRateMs;
        }

        /// <summary>Clears all hold state (e.g. after a disconnect).</summary>
        public void Reset()
        {
            _previousButtons = 0;
            _hadPrevious = false;
            _nextDpadRepeat.Clear();
            _stickDirection = ControllerAction.None;
        }

        /// <summary>Computes the actions represented by the current frame. Poll continuously.</summary>
        public List<ControllerAction> Update(in XInputStateRaw current, DateTime nowUtc)
        {
            var actions = new List<ControllerAction>();

            if (_hadPrevious && current.PacketNumber == LastPacketNumber)
            {
                AddDpadRepeats(current.WButtons, nowUtc, actions);
                AddStickRepeats(current, nowUtc, actions);
                return actions;
            }

            LastPacketNumber = current.PacketNumber;
            SeenPackets = true;

            var buttons = current.WButtons;
            var pressed = _hadPrevious ? (_previousButtons ^ buttons) & buttons : buttons;

            var dir = StickDirection(current.ThumbLX, current.ThumbLY);
            if (dir != _stickDirection)
            {
                if (dir != ControllerAction.None)
                {
                    actions.Add(dir);
                }
                _stickDirection = dir;
                _stickNextRepeat = nowUtc.AddMilliseconds(RepeatDelayMs);
            }

            if ((pressed & DPadUp) != 0) actions.Add(ControllerAction.Up);
            if ((pressed & DPadDown) != 0) actions.Add(ControllerAction.Down);
            if ((pressed & DPadLeft) != 0) actions.Add(ControllerAction.Left);
            if ((pressed & DPadRight) != 0) actions.Add(ControllerAction.Right);

            if ((pressed & A) != 0) actions.Add(ControllerAction.Select);
            if ((pressed & B) != 0 || (pressed & Back) != 0) actions.Add(ControllerAction.Back);
            if ((pressed & X) != 0) actions.Add(ControllerAction.ContextAction);
            if ((pressed & Y) != 0) actions.Add(ControllerAction.QuickSettings);
            if ((pressed & Start) != 0) actions.Add(ControllerAction.ControlCenter);

            foreach (var mask in new[] { DPadUp, DPadDown, DPadLeft, DPadRight })
            {
                if ((buttons & mask) != 0)
                {
                    if (!_nextDpadRepeat.ContainsKey(mask))
                    {
                        _nextDpadRepeat[mask] = nowUtc.AddMilliseconds(RepeatDelayMs);
                    }
                }
                else
                {
                    _nextDpadRepeat.Remove(mask);
                }
            }

            _previousButtons = buttons;
            _hadPrevious = true;

            AddDpadRepeats(buttons, nowUtc, actions);
            AddStickRepeats(current, nowUtc, actions);
            return actions;
        }

        private void AddDpadRepeats(ushort buttons, DateTime now, List<ControllerAction> actions)
        {
            if (_nextDpadRepeat.Count == 0) return;
            var updated = new Dictionary<ushort, DateTime>();
            foreach (var pair in _nextDpadRepeat)
            {
                if ((buttons & pair.Key) == 0) continue; // released
                if (now < pair.Value)
                {
                    updated[pair.Key] = pair.Value;
                    continue;
                }
                actions.Add(ActionForMask(pair.Key));
                updated[pair.Key] = now.AddMilliseconds(RepeatRateMs);
            }
            _nextDpadRepeat.Clear();
            foreach (var pair in updated)
            {
                _nextDpadRepeat[pair.Key] = pair.Value;
            }
        }

        private void AddStickRepeats(in XInputStateRaw state, DateTime now, List<ControllerAction> actions)
        {
            var dir = StickDirection(state.ThumbLX, state.ThumbLY);
            if (dir == ControllerAction.None)
            {
                _stickDirection = ControllerAction.None;
                return;
            }
            if (dir != _stickDirection)
            {
                _stickDirection = dir;
                _stickNextRepeat = now.AddMilliseconds(RepeatDelayMs);
                return;
            }
            if (now >= _stickNextRepeat)
            {
                actions.Add(dir);
                _stickNextRepeat = now.AddMilliseconds(RepeatRateMs);
            }
        }

        private static ControllerAction ActionForMask(ushort mask)
        {
            switch (mask)
            {
                case DPadUp: return ControllerAction.Up;
                case DPadDown: return ControllerAction.Down;
                case DPadLeft: return ControllerAction.Left;
                case DPadRight: return ControllerAction.Right;
                default: return ControllerAction.None;
            }
        }

        /// <summary>Resolves the dominant left-stick direction; None inside the deadzone.</summary>
        public static ControllerAction StickDirection(short lx, short ly)
        {
            var ax = Math.Abs((int)lx);
            var ay = Math.Abs((int)ly);
            if (ax < LeftThumbDeadzone && ay < LeftThumbDeadzone) return ControllerAction.None;
            if (ay >= ax) return ly < 0 ? ControllerAction.Up : ControllerAction.Down;
            return lx < 0 ? ControllerAction.Left : ControllerAction.Right;
        }
    }
}
