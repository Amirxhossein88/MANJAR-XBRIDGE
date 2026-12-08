using System;
using System.IO;
using System.Linq;
using ManjarXBridge.Configuration;
using ManjarXBridge.Logging;
using Newtonsoft.Json;
using Xunit;

namespace ManjarXBridge.Tests
{
    public sealed class TestLogger : ILogger
    {
#pragma warning disable 0067
        public event Action<LogEvent> Emitted;
#pragma warning restore 0067
        public System.Collections.Generic.List<string> Messages { get; } = new System.Collections.Generic.List<string>();
        public void Debug(string category, string message, Exception exception = null) { }
        public void Info(string category, string message, Exception exception = null) { Messages.Add(message); }
        public void Warn(string category, string message, Exception exception = null) { Messages.Add(message); }
        public void Error(string category, string message, Exception exception = null) { Messages.Add(message); }
        public void Fatal(string category, string message, Exception exception = null) { Messages.Add(message); }
        public void Log(LogEvent logEvent) { }
        public void Dispose() { }
    }

    public class SettingsStoreTests : IDisposable
    {
        private readonly string _root;
        private readonly TestLogger _log = new TestLogger();

        public SettingsStoreTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "mxb-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, true); } catch { }
        }

        private SettingsStore CreateStore() => new SettingsStore(_log, _root);

        [Fact]
        public void Load_WithMissingFile_ReturnsDefaults()
        {
            var store = CreateStore();
            var settings = store.Load();
            Assert.NotNull(settings);
            Assert.Equal("Balanced", settings.Performance.SelectedProfile.ToString());
            Assert.True(settings.Window.RememberBounds);
        }

        [Fact]
        public void Save_WritesJsonFile_AndLoadRoundTrips()
        {
            var store = CreateStore();
            var settings = store.Load();
            settings.Theme.Accent = "MagentaStorm";
            var game = new ManjarXBridge.Core.Games.GameEntry
            {
                Name = "Test Game",
                ExecutablePath = @"C:\Games\Test\game.exe"
            };
            settings.Games.Add(game);
            settings.SelectedGameId = game.Id.ToString();
            store.Save(settings);

            Assert.True(File.Exists(store.SettingsFilePath));

            var store2 = CreateStore();
            var reloaded = store2.Load();
            Assert.Single(reloaded.Games);
            Assert.Equal("Test Game", reloaded.Games[0].Name);
            Assert.Equal(game.Id, reloaded.Games[0].Id);
            Assert.Equal("MagentaStorm", reloaded.Theme.Accent);
        }

        [Fact]
        public void Save_CreatesBackup_OfPreviousFile()
        {
            var store = CreateStore();
            var settings = store.Load();
            settings.Theme.WindowTheme = "Carbon";
            store.Save(settings);
            settings.Theme.WindowTheme = "Nebula";
            store.Save(settings);

            var backups = Directory.GetFiles(store.BackupsDirectory, "settings-backup-*.json");
            Assert.True(backups.Length >= 1);
        }

        [Fact]
        public void Load_WithCorruptedJson_RecoversWithDefaults_AndQuarantines()
        {
            var store = CreateStore();
            store.Load();

            Directory.CreateDirectory(Path.GetDirectoryName(store.SettingsFilePath));
            File.WriteAllText(store.SettingsFilePath, "{ this is not valid json !!!");

            var store2 = CreateStore();
            var settings = store2.Load();

            Assert.NotNull(settings);
            Assert.Single(_log.Messages, m => m.Contains("Settings JSON is corrupted"));

            var quarantined = Directory.GetFiles(Path.GetDirectoryName(store.SettingsFilePath), "settings.corrupt-*.json");
            Assert.Single(quarantined);
        }

        [Fact]
        public void RestoreLatestBackup_RestoresPriorContent()
        {
            var store = CreateStore();
            var settings = store.Load();
            settings.Theme.Accent = "UltraViolet";
            store.Save(settings);

            settings.Theme.Accent = "IrisBlue";
            store.Save(settings);

            Assert.True(store.RestoreLatestBackup());
            Assert.Equal("UltraViolet", store.Current.Theme.Accent);
        }

        [Fact]
        public void Json_IsCamelCased()
        {
            var store = CreateStore();
            var settings = store.Load();
            settings.Theme.WindowTheme = "Carbon";
            store.Save(settings);
            var json = File.ReadAllText(store.SettingsFilePath);
            Assert.Contains("\"windowTheme\"", json);
            Assert.Contains("\"settingsVersion\"", json);
        }

        [Fact]
        public void JsonConverters_HandleDetectedValue_Unknown()
        {
            var snapshot = new ManjarXBridge.Core.Hardware.HardwareSnapshot
            {
                Cpu = ManjarXBridge.Core.Hardware.CpuInfo.Unknown()
            };
            var json = JsonConvert.SerializeObject(snapshot, JsonSerializerFactory.Create());
            var restored = JsonConvert.DeserializeObject<ManjarXBridge.Core.Hardware.HardwareSnapshot>(json, JsonSerializerFactory.Create());
            Assert.False(restored.Cpu.Name.HasValue);
            Assert.Equal("Unknown", restored.Cpu.Name.Display);
        }
    }
}
