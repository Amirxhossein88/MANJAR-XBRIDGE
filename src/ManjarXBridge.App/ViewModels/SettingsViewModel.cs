using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.App.Models;
using ManjarXBridge.App.Services;
using ManjarXBridge.Configuration;
using ManjarXBridge.Logging;

namespace ManjarXBridge.App.ViewModels
{
    public sealed class SettingsViewModel : ViewModelBase
    {
        private string _saveHint = "Changes are saved automatically to %LocalAppData%\\ManjarXBridge\\config\\settings.json";

        public SettingsViewModel()
        {
            var settings = ServiceHub.Settings.Current;

            _selectedWindowTheme = settings.Theme.WindowTheme;
            _selectedAccent = settings.Theme.Accent;
            WindowThemes = new ObservableCollection<NamedOptionViewModel>(
                ThemeService.WindowThemes.Select(t => new NamedOptionViewModel(t)));
            Accents = new ObservableCollection<NamedOptionViewModel>(
                ThemeService.Accents.Select(a => new NamedOptionViewModel(a)));
            SyncSelection();

            AutoDetectOnStart = settings.General.AutoDetectOnStart;
            AutoSelectFirstGame = settings.General.AutoSelectFirstGame;
            LiveLogTail = settings.General.LiveLogTail;
            RememberBounds = settings.Window.RememberBounds;
            DefaultArguments = settings.Launch.DefaultArguments;
            AlwaysUseExeDirectory = settings.Launch.AlwaysUseExeDirectory;
            EnginesRootPath = settings.Compatibility.EnginesRootPath;

            SelectThemeCommand = new Core.Mvvm.RelayCommand(o =>
            {
                var option = o as NamedOptionViewModel;
                if (option != null)
                {
                    SelectedWindowTheme = option.Name;
                }
            });
            SelectAccentCommand = new Core.Mvvm.RelayCommand(o =>
            {
                var option = o as NamedOptionViewModel;
                if (option != null)
                {
                    SelectedAccent = option.Name;
                }
            });
            BrowseEnginesCommand = new Core.Mvvm.RelayCommand(BrowseEnginesRoot);
            OpenDataCommand = new Core.Mvvm.RelayCommand(OpenDataFolder);
            OpenLogsCommand = new Core.Mvvm.RelayCommand(OpenLogsFolder);
            BackupCommand = new Core.Mvvm.RelayCommand(BackupNow);
            RestoreCommand = new Core.Mvvm.RelayCommand(RestoreLatestBackup);
            ResetCommand = new Core.Mvvm.RelayCommand(ResetToDefaults);
            BrowseHeroCommand = new Core.Mvvm.RelayCommand(BrowseHeroBackground);
            ClearHeroCommand = new Core.Mvvm.RelayCommand(ClearHeroBackground);
        }

        public Core.Mvvm.RelayCommand SelectThemeCommand { get; }
        public Core.Mvvm.RelayCommand SelectAccentCommand { get; }
        public Core.Mvvm.RelayCommand BrowseEnginesCommand { get; }
        public Core.Mvvm.RelayCommand OpenDataCommand { get; }
        public Core.Mvvm.RelayCommand OpenLogsCommand { get; }
        public Core.Mvvm.RelayCommand BackupCommand { get; }
        public Core.Mvvm.RelayCommand RestoreCommand { get; }
        public Core.Mvvm.RelayCommand ResetCommand { get; }
        public ObservableCollection<NamedOptionViewModel> WindowThemes { get; }
        public ObservableCollection<NamedOptionViewModel> Accents { get; }

        /// <summary>Named selectable option with a highlight flag.</summary>
        public sealed class NamedOptionViewModel : Core.Mvvm.ObservableObject
        {
            private bool _selected;
            public NamedOptionViewModel(string name) { Name = name; }
            public string Name { get; }
            public bool Selected
            {
                get => _selected;
                set => Set(ref _selected, value);
            }
        }

        private void SyncSelection()
        {
            foreach (var theme in WindowThemes)
            {
                theme.Selected = string.Equals(theme.Name, _selectedWindowTheme, StringComparison.OrdinalIgnoreCase);
            }
            foreach (var accent in Accents)
            {
                accent.Selected = string.Equals(accent.Name, _selectedAccent, StringComparison.OrdinalIgnoreCase);
            }
        }

        public string DataRootText => ServiceHub.Settings.DataRoot;
        public string LogsFolderText => ServiceHub.Settings.LogsDirectory;
        public string EnginesDefaultText => Path.Combine(ServiceHub.Settings.DataRoot, "engines");

        public string VersionText => "MANJAR XBRIDGE v" + ServiceHub.Version;
        public string SloganText => ServiceHub.Slogan;

        public string SaveHint
        {
            get => _saveHint;
            set => Set(ref _saveHint, value);
        }

        private string _selectedWindowTheme;
        private string _selectedAccent;
        private bool _autoDetectOnStart;
        private bool _autoSelectFirstGame;
        private bool _liveLogTail;
        private bool _rememberBounds;
        private string _defaultArguments;
        private bool _alwaysUseExeDirectory;
        private string _enginesRootPath;

        public string SelectedWindowTheme
        {
            get => _selectedWindowTheme;
            set
            {
                if (Set(ref _selectedWindowTheme, value) && value != null)
                {
                    ServiceHub.Themes.Apply(value, null);
                    ServiceHub.Settings.Current.Theme.WindowTheme = value;
                    SaveQuietly();
                }
            }
        }

        public string SelectedAccent
        {
            get => _selectedAccent;
            set
            {
                if (Set(ref _selectedAccent, value) && value != null)
                {
                    ServiceHub.Themes.Apply(null, value);
                    ServiceHub.Settings.Current.Theme.Accent = value;
                    SaveQuietly();
                }
            }
        }

        public bool AutoDetectOnStart
        {
            get => _autoDetectOnStart;
            set
            {
                if (Set(ref _autoDetectOnStart, value))
                {
                    ServiceHub.Settings.Current.General.AutoDetectOnStart = value;
                    SaveQuietly();
                }
            }
        }

        public bool AutoSelectFirstGame
        {
            get => _autoSelectFirstGame;
            set
            {
                if (Set(ref _autoSelectFirstGame, value))
                {
                    ServiceHub.Settings.Current.General.AutoSelectFirstGame = value;
                    SaveQuietly();
                }
            }
        }

        public bool LiveLogTail
        {
            get => _liveLogTail;
            set
            {
                if (Set(ref _liveLogTail, value))
                {
                    ServiceHub.Settings.Current.General.LiveLogTail = value;
                    SaveQuietly();
                }
            }
        }

        public bool RememberBounds
        {
            get => _rememberBounds;
            set
            {
                if (Set(ref _rememberBounds, value))
                {
                    ServiceHub.Settings.Current.Window.RememberBounds = value;
                    SaveQuietly();
                }
            }
        }

        public string DefaultArguments
        {
            get => _defaultArguments;
            set
            {
                if (Set(ref _defaultArguments, value))
                {
                    ServiceHub.Settings.Current.Launch.DefaultArguments = value;
                    SaveQuietly();
                }
            }
        }

        public bool AlwaysUseExeDirectory
        {
            get => _alwaysUseExeDirectory;
            set
            {
                if (Set(ref _alwaysUseExeDirectory, value))
                {
                    ServiceHub.Settings.Current.Launch.AlwaysUseExeDirectory = value;
                    SaveQuietly();
                }
            }
        }

        public string EnginesRootPath
        {
            get => _enginesRootPath;
            set
            {
                if (Set(ref _enginesRootPath, value))
                {
                    ServiceHub.Settings.Current.Compatibility.EnginesRootPath = value;
                    SaveQuietly();
                }
            }
        }

        // ---------- actions ----------

        public void BrowseEnginesRoot()
        {
            var path = ServiceHub.Dialogs.PickFolder();
            if (!string.IsNullOrWhiteSpace(path))
            {
                EnginesRootPath = path;
            }
        }

        public void OpenDataFolder() => OpenFolder(ServiceHub.Settings.DataRoot);
        public void OpenLogsFolder() => OpenFolder(ServiceHub.Settings.LogsDirectory);

        public void BackupNow()
        {
            var path = ServiceHub.Settings.BackupNow();
            SaveHint = path != null ? "Backup created: " + path : "Nothing to back up yet (settings file not written).";
        }

        public void RestoreLatestBackup()
        {
            if (!ServiceHub.Dialogs.Confirm("Restore backup",
                "Replace the current settings with the newest backup? The application will reload its configuration.",
                "Restore"))
            {
                return;
            }
            var ok = ServiceHub.Settings.RestoreLatestBackup();
            SaveHint = ok ? "Settings restored from the latest backup." : "No backup was found.";
            if (ok)
            {
                ApplyLoadedSettings();
            }
        }

        public void ResetToDefaults()
        {
            if (!ServiceHub.Dialogs.Confirm("Reset settings",
                "Reset all settings to defaults? The current settings file is backed up first.",
                "Reset", true))
            {
                return;
            }
            try
            {
                ServiceHub.Settings.ResetToDefaults();
                SaveHint = "Settings were reset to defaults.";
                ApplyLoadedSettings();
            }
            catch (Exception ex)
            {
                ServiceHub.Log.Error("settings", "Reset to defaults failed.", ex);
                SaveHint = "Reset failed - see logs.";
            }
        }

        private void ApplyLoadedSettings()
        {
            var s = ServiceHub.Settings.Current;
            _selectedWindowTheme = s.Theme.WindowTheme;
            _selectedAccent = s.Theme.Accent;
            SyncSelection();
            AutoDetectOnStart = s.General.AutoDetectOnStart;
            AutoSelectFirstGame = s.General.AutoSelectFirstGame;
            LiveLogTail = s.General.LiveLogTail;
            RememberBounds = s.Window.RememberBounds;
            DefaultArguments = s.Launch.DefaultArguments;
            AlwaysUseExeDirectory = s.Launch.AlwaysUseExeDirectory;
            EnginesRootPath = s.Compatibility.EnginesRootPath;
            Audio = new AudioSettingsProxy(s.Audio);
            Experience = new ExperienceSettingsProxy(s.Experience);
            Raise(nameof(HeroBackgroundPath));
            Raise(nameof(DataRootText));
        }

        // ---------- v0.3.0: audio + experience ----------

        private AudioSettingsProxy _audio;

        public AudioSettingsProxy Audio
        {
            get => _audio;
            private set
            {
                if (Set(ref _audio, value))
                {
                    SaveQuietly();
                }
            }
        }

        private ExperienceSettingsProxy _experience;

        public ExperienceSettingsProxy Experience
        {
            get => _experience;
            private set => Set(ref _experience, value);
        }

        public string HeroBackgroundPath
        {
            get => ServiceHub.Settings.Current.Experience.HeroBackgroundPath;
            set
            {
                if (_experience != null)
                {
                    _experience.HeroBackgroundPath = value ?? "";
                }
                Raise(nameof(HeroBackgroundPath));
                SaveQuietly();
            }
        }

        public Core.Mvvm.RelayCommand BrowseHeroCommand { get; }

        public Core.Mvvm.RelayCommand ClearHeroCommand { get; }

        private void BrowseHeroBackground()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Choose hero background artwork",
                Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp|All files|*.*"
            };
            if (dialog.ShowDialog() == true)
            {
                // Store the image path as user configuration; MANJAR never copies or
                // redistributes game assets - this is the user's own chosen artwork.
                HeroBackgroundPath = dialog.FileName;
                ServiceHub.Log.Info("settings", "Hero background set to user artwork.");
            }
        }

        private void ClearHeroBackground()
        {
            HeroBackgroundPath = "";
        }

        private static void OpenFolder(string path)
        {
            try
            {
                if (!Directory.Exists(path))
                {
                    Directory.CreateDirectory(path);
                }
                System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception ex)
            {
                ServiceHub.Log.Warn("settings", "Could not open folder: " + path, ex);
            }
        }

        private void SaveQuietly()
        {
            try
            {
                ServiceHub.Settings.Save(ServiceHub.Settings.Current);
            }
            catch (Exception ex)
            {
                ServiceHub.Log.Error("settings", "Saving settings failed.", ex);
                SaveHint = "Saving failed - see logs.";
            }
        }
    }
}
