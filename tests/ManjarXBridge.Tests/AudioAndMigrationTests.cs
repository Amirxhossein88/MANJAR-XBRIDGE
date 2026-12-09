using System;
using System.Collections.Generic;
using System.IO;
using ManjarXBridge.Configuration;
using Xunit;

namespace ManjarXBridge.Tests
{
    // ================= Audio policy (v0.3.0 Part 3) =================

    public class AudioPolicyTests
    {
        [Fact]
        public void Interface_Volume_Is_Master_Times_Interface()
        {
            var settings = new AudioSettings { MasterVolume = 50, InterfaceVolume = 40, EnableInterfaceSounds = true };
            var volume = AudioPolicy.ComputeInterfaceVolume(settings);
            Assert.Equal(0.5 * 0.4, volume, 4);
        }

        [Fact]
        public void Mute_All_Silences_Everything()
        {
            var settings = new AudioSettings { MasterVolume = 100, InterfaceVolume = 100, MuteAll = true, EnableInterfaceSounds = true };
            Assert.Equal(0.0, AudioPolicy.ComputeInterfaceVolume(settings));
            Assert.Equal(0.0, AudioPolicy.ComputeAmbientVolume(settings));
        }

        [Fact]
        public void Disabled_Interface_Sounds_Play_Nothing()
        {
            var settings = new AudioSettings { MasterVolume = 100, InterfaceVolume = 100, EnableInterfaceSounds = false };
            Assert.Equal(0.0, AudioPolicy.ComputeInterfaceVolume(settings));
        }

        [Fact]
        public void Disabled_Ambient_Plays_Nothing()
        {
            var settings = new AudioSettings { MasterVolume = 100, AmbientVolume = 100, EnableAmbientAudio = false };
            Assert.Equal(0.0, AudioPolicy.ComputeAmbientVolume(settings));
        }

        [Fact]
        public void Ambient_Is_Resolved_Below_Interface()
        {
            var settings = new AudioSettings
            {
                MasterVolume = 100, InterfaceVolume = 100, AmbientVolume = 100,
                EnableInterfaceSounds = true, EnableAmbientAudio = true
            };
            Assert.True(AudioPolicy.ComputeAmbientVolume(settings) < AudioPolicy.ComputeInterfaceVolume(settings));
        }

        [Fact]
        public void Volumes_Are_Clamped()
        {
            Assert.Equal(0, AudioPolicy.ClampVolume(-5));
            Assert.Equal(100, AudioPolicy.ClampVolume(150));
            Assert.Equal(50, AudioPolicy.ClampVolume(50));
        }

        [Fact]
        public void Out_Of_Range_Setting_Values_Are_Clamped_In_Computation()
        {
            var settings = new AudioSettings { MasterVolume = 500, InterfaceVolume = -20, EnableInterfaceSounds = true };
            // 500 -> 100, -20 -> 0 => silent
            Assert.Equal(0.0, AudioPolicy.ComputeInterfaceVolume(settings));
        }

        [Fact]
        public void Navigation_Sounds_Debounce_Tighter_Than_Dialogs()
        {
            Assert.True(AudioPolicy.DebounceMs(InterfaceSound.Focus) <= AudioPolicy.DebounceMs(InterfaceSound.Select));
            Assert.Equal(30, AudioPolicy.DebounceMs(InterfaceSound.Navigate));
        }

        [Fact]
        public void Rapid_Focus_Replays_Are_Debounced()
        {
            var now = DateTime.UtcNow;
            Assert.True(AudioPolicy.ShouldPlay(null, now, InterfaceSound.Focus));
            Assert.False(AudioPolicy.ShouldPlay(now, now.AddMilliseconds(10), InterfaceSound.Focus));
            Assert.True(AudioPolicy.ShouldPlay(now, now.AddMilliseconds(40), InterfaceSound.Focus));
        }

        [Fact]
        public void Select_Sound_Uses_Longer_Debounce()
        {
            var now = DateTime.UtcNow;
            Assert.False(AudioPolicy.ShouldPlay(now, now.AddMilliseconds(40), InterfaceSound.Select));
            Assert.True(AudioPolicy.ShouldPlay(now, now.AddMilliseconds(80), InterfaceSound.Select));
        }
    }

    // ================= Settings migration v2 -> v3 (v0.3.0 Part 11) =================

    public class SettingsMigrationV3Tests
    {
        private static AppSettings FromJson(string json)
        {
            var serializer = Newtonsoft.Json.JsonSerializer.CreateDefault();
            using (var reader = new Newtonsoft.Json.JsonTextReader(new System.IO.StringReader(json)))
            {
                return serializer.Deserialize<AppSettings>(reader);
            }
        }

        [Fact]
        public void V2_Settings_Gain_Audio_And_Experience_Sections()
        {
            var json = @"{ ""SettingsVersion"": 2, ""AppVersionAtLastSave"": ""0.2.0"",
 ""Theme"": { ""WindowTheme"": ""Obsidian"", ""Accent"": ""VioletPulse"" },
 ""Gta"": { ""GameFolder"": ""D:\\Games\\GTA VI"", ""SelectedGtaProfile"": ""rx580-balanced"" } }";
            var settings = SettingsMigrator.Migrate(FromJson(json), null);

            Assert.NotNull(settings.Audio);
            Assert.NotNull(settings.Experience);
            Assert.Equal(3, settings.SettingsVersion);
            Assert.Equal("Obsidian", settings.Theme.WindowTheme);
            Assert.Equal("D:\\Games\\GTA VI", settings.Gta.GameFolder);
            Assert.Equal("rx580-balanced", settings.Gta.SelectedGtaProfile);
        }

        [Fact]
        public void V2_Files_Default_To_Quiet_Console()
        {
            var settings = SettingsMigrator.Migrate(FromJson("{ \"SettingsVersion\": 2 }"), null);
            // Ambient off by default; interface sounds on; 16 GB experimental flags unset.
            Assert.False(settings.Audio.EnableAmbientAudio);
            Assert.True(settings.Audio.EnableInterfaceSounds);
            Assert.False(settings.Experience.ReduceMotion);
            Assert.False(settings.Experience.LowEndVisualMode);
        }

        [Fact]
        public void Broken_Controller_Timing_Is_Clamped()
        {
            var json = @"{ ""SettingsVersion"": 2, ""Experience"": { ""ControllerRepeatDelayMs"": 9999, ""ControllerRepeatRateMs"": -5 } }";
            var settings = SettingsMigrator.Migrate(FromJson(json), null);
            Assert.InRange(settings.Experience.ControllerRepeatDelayMs, 120, 600);
            Assert.InRange(settings.Experience.ControllerRepeatRateMs, 60, 400);
            Assert.Equal(350, settings.Experience.ControllerRepeatDelayMs);
            Assert.Equal(170, settings.Experience.ControllerRepeatRateMs);
        }

        [Fact]
        public void Broken_Audio_Volumes_Are_Clamped()
        {
            var json = @"{ ""SettingsVersion"": 2, ""Audio"": { ""MasterVolume"": 900, ""AmbientVolume"": -3 } }";
            var settings = SettingsMigrator.Migrate(FromJson(json), null);
            Assert.InRange(settings.Audio.MasterVolume, 0, 100);
            Assert.InRange(settings.Audio.AmbientVolume, 0, 100);
            Assert.Equal(70, settings.Audio.MasterVolume);
            Assert.Equal(35, settings.Audio.AmbientVolume);
        }

        [Fact]
        public void Null_Settings_Fall_Back_To_Factory()
        {
            var settings = SettingsMigrator.Migrate(null, null);
            Assert.NotNull(settings);
            Assert.Equal(3, settings.SettingsVersion);
        }
    }
}
