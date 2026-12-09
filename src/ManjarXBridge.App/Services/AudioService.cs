using System;
using System.Collections.Generic;
using System.Windows.Media;
using ManjarXBridge.Configuration;
using ManjarXBridge.Logging;

namespace ManjarXBridge.App.Services
{
    public interface IAudioService
    {
        /// <summary>Applies current audio settings (volumes, mutes, ambient state).</summary>
        void UpdateSettings(AudioSettings settings);
        /// <summary>Plays one interface sound if enabled and not debounced. Never blocks the UI thread.</summary>
        void Play(InterfaceSound sound);
        /// <summary>Stops all playback and releases media players.</summary>
        void Shutdown();
    }

    /// <summary>
    /// WPF sound engine. Uses a small pool of preloaded MediaPlayer instances per
    /// sound (round-robin) so rapid navigation never re-opens media or overlaps
    /// itself audibly. All work happens through the WPF media stack - no external
    /// audio libraries, nothing blocking the UI thread.
    /// </summary>
    public sealed class AudioService : IAudioService, IDisposable
    {
        private const string BaseUri = "pack://application:,,,/Assets/Audio/";

        private readonly Dictionary<InterfaceSound, List<MediaPlayer>> _pool =
            new Dictionary<InterfaceSound, List<MediaPlayer>>();
        private readonly Dictionary<InterfaceSound, int> _next = new Dictionary<InterfaceSound, int>();
        private readonly Dictionary<InterfaceSound, DateTime?> _lastPlayed =
            new Dictionary<InterfaceSound, DateTime?>();
        private readonly Dictionary<InterfaceSound, bool> _failed = new Dictionary<InterfaceSound, bool>();

        private readonly ILogger _logger;
        private AudioSettings _settings = new AudioSettings();

        private MediaPlayer _ambient;
        private bool _ambientFailed;
        private bool _ambientActive;
        private bool _disposed;

        public AudioService(ILogger logger)
        {
            _logger = logger;
            foreach (InterfaceSound s in Enum.GetValues(typeof(InterfaceSound)))
            {
                _lastPlayed[s] = null;
                _next[s] = 0;
            }
        }

        public void UpdateSettings(AudioSettings settings)
        {
            if (settings != null)
            {
                _settings = settings;
            }
            ApplyAmbientState();
        }

        public void Play(InterfaceSound sound)
        {
            if (_disposed) return;
            var volume = AudioPolicy.ComputeInterfaceVolume(_settings);
            if (volume <= 0.0) return;
            if (_failed.TryGetValue(sound, out var failed) && failed) return;
            if (!AudioPolicy.ShouldPlay(_lastPlayed[sound], DateTime.UtcNow, sound)) return;

            try
            {
                var player = GetPlayer(sound);
                if (player == null) return;
                player.Volume = volume;
                player.Position = TimeSpan.Zero;
                player.Play();
                _lastPlayed[sound] = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                _logger?.Warn("audio", "Could not play " + sound + ": " + ex.Message);
                _failed[sound] = true;
            }
        }

        private MediaPlayer GetPlayer(InterfaceSound sound)
        {
            if (!_pool.TryGetValue(sound, out var list))
            {
                list = new List<MediaPlayer>();
                _pool[sound] = list;
            }

            // Grow the pool up to 3 instances per sound; recycle round-robin.
            if (list.Count < 3)
            {
                var fresh = CreatePlayer(sound);
                if (fresh == null) return null;
                list.Add(fresh);
                _next[sound] = 0;
                return fresh;
            }

            var idx = _next[sound] % list.Count;
            _next[sound] = idx + 1;
            return list[idx];
        }

        private MediaPlayer CreatePlayer(InterfaceSound sound)
        {
            try
            {
                var player = new MediaPlayer();
                player.Open(new Uri(BaseUri + SoundFileName(sound), UriKind.Absolute));
                player.MediaFailed += (s, e) =>
                {
                    _failed[sound] = true;
                    _logger?.Warn("audio", "Media failed for " + sound + ": " + (e.ErrorException != null ? e.ErrorException.Message : "unknown"));
                };
                return player;
            }
            catch (Exception ex)
            {
                _logger?.Warn("audio", "Could not create player for " + sound + ": " + ex.Message);
                _failed[sound] = true;
                return null;
            }
        }

        private static string SoundFileName(InterfaceSound sound)
        {
            switch (sound)
            {
                case InterfaceSound.Startup: return "startup.wav";
                case InterfaceSound.Focus: return "focus.wav";
                case InterfaceSound.Navigate: return "navigate.wav";
                case InterfaceSound.Select: return "select.wav";
                case InterfaceSound.Back: return "back.wav";
                case InterfaceSound.Notify: return "notify.wav";
                case InterfaceSound.Warning: return "warning.wav";
                case InterfaceSound.Error: return "error.wav";
                case InterfaceSound.Launch: return "launch.wav";
                case InterfaceSound.Ready: return "ready.wav";
                default: return "notify.wav";
            }
        }

        private void ApplyAmbientState()
        {
            var volume = AudioPolicy.ComputeAmbientVolume(_settings);
            var shouldPlay = volume > 0.0 && !_ambientFailed;

            if (!shouldPlay)
            {
                if (_ambient != null && _ambientActive)
                {
                    try { _ambient.Stop(); } catch { }
                    _ambientActive = false;
                }
                return;
            }

            try
            {
                if (_ambient == null)
                {
                    _ambient = new MediaPlayer();
                    _ambient.Open(new Uri(BaseUri + "ambient.wav", UriKind.Absolute));
                    _ambient.MediaFailed += (s, e) =>
                    {
                        _ambientFailed = true;
                        _ambientActive = false;
                        _logger?.Warn("audio", "Ambient media failed: " + (e.ErrorException != null ? e.ErrorException.Message : "unknown"));
                    };
                    _ambient.MediaEnded += (s, e) =>
                    {
                        // Seamless console-style loop.
                        if (_ambientActive)
                        {
                            try
                            {
                                _ambient.Position = TimeSpan.Zero;
                                _ambient.Play();
                            }
                            catch { _ambientActive = false; }
                        }
                    };
                }

                _ambient.Volume = volume;
                if (!_ambientActive)
                {
                    _ambient.Position = TimeSpan.Zero;
                    _ambient.Play();
                    _ambientActive = true;
                }
            }
            catch (Exception ex)
            {
                _ambientFailed = true;
                _logger?.Warn("audio", "Ambient audio unavailable: " + ex.Message);
            }
        }

        public void Shutdown()
        {
            try { _ambient?.Stop(); _ambient?.Close(); } catch { }
            _ambient = null;
            _ambientActive = false;
            foreach (var list in _pool.Values)
            {
                foreach (var p in list)
                {
                    try { p.Stop(); p.Close(); } catch { }
                }
            }
            _pool.Clear();
            _disposed = true;
        }

        public void Dispose() => Shutdown();
    }
}
