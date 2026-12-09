using System;

namespace ManjarXBridge.Configuration
{
    /// <summary>The interface sound set (all original, generated WAVs - see docs/AUDIO-LICENSING.md).</summary>
    public enum InterfaceSound
    {
        Startup,
        Focus,
        Navigate,
        Select,
        Back,
        Notify,
        Warning,
        Error,
        Launch,
        Ready
    }

    /// <summary>
    /// Pure decision logic for audio playback, kept static so it is unit-testable
    /// without any audio device. Implements the sound-debouncing and volume rules
    /// of the NEBULA PULSE sound design.
    /// </summary>
    public static class AudioPolicy
    {
        public static int ClampVolume(int value)
        {
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }

        /// <summary>Final 0..1 volume for an interface sound: master x interface, muted to zero.</summary>
        public static double ComputeInterfaceVolume(AudioSettings s)
        {
            if (s == null || s.MuteAll || !s.EnableInterfaceSounds) return 0.0;
            var master = ClampVolume(s.MasterVolume) / 100.0;
            var iface = ClampVolume(s.InterfaceVolume) / 100.0;
            return master * iface;
        }

        /// <summary>Final 0..1 volume for the ambient loop.</summary>
        public static double ComputeAmbientVolume(AudioSettings s)
        {
            if (s == null || s.MuteAll || !s.EnableAmbientAudio) return 0.0;
            var master = ClampVolume(s.MasterVolume) / 100.0;
            var ambient = ClampVolume(s.AmbientVolume) / 100.0;
            return master * ambient * 0.6; // ambience sits further back in the mix
        }

        /// <summary>
        /// Prevents rapid-fire overlapping of the same sound. Navigation-grade sounds
        /// (focus/navigate) use a short 30 ms debounce; everything else 70 ms.
        /// </summary>
        public static int DebounceMs(InterfaceSound sound)
        {
            return sound == InterfaceSound.Focus || sound == InterfaceSound.Navigate ? 30 : 70;
        }

        public static bool ShouldPlay(DateTime? lastPlayedUtc, DateTime nowUtc, InterfaceSound sound)
        {
            if (lastPlayedUtc == null) return true;
            return (nowUtc - lastPlayedUtc.Value).TotalMilliseconds >= DebounceMs(sound);
        }
    }
}
