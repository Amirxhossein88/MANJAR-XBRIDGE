using System;
using System.Collections.ObjectModel;
using System.Linq;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.Configuration;
using ManjarXBridge.Core.Mvvm;
using ManjarXBridge.GtaSupport.Runtime;

namespace ManjarXBridge.App.ViewModels
{
    /// <summary>Selectable option row helper shared by the graphics page controls.</summary>
    public sealed class GraphicsOptionViewModel : Core.Mvvm.ObservableObject
    {
        private bool _selected;

        public string Value { get; }
        public string Label { get; }
        public string Note { get; }
        public string DisabledNote { get; }

        public GraphicsOptionViewModel(string value, string label, string note = null,
            bool isEnabled = true, string disabledNote = null)
        {
            Value = value;
            Label = label;
            Note = note;
            _isEnabled = isEnabled;
            DisabledNote = disabledNote;
        }

        private bool _isEnabled;

        public bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                if (Set(ref _isEnabled, value))
                {
                    Raise(nameof(IsEnabled));
                }
            }
        }

        public bool Selected
        {
            get => _selected;
            set => Set(ref _selected, value);
        }
    }

    /// <summary>
    /// Graphics Settings: only verified upstream options (Old Wolf output resolutions,
    /// graphics profiles, upscalers, frame generation). Everything is stored configuration
    /// in MANJAR; the user applies it inside Old Wolf - MANJAR never writes runtime files.
    /// </summary>
    public sealed class GraphicsViewModel : ViewModelBase
    {
        private GtaGraphicsProfile _active;
        private string _saveHint = "";
        private string _runtimeGateText = "";

        public GraphicsViewModel()
        {
            Profiles = new ObservableCollection<GraphicsOptionViewModel>
            {
                new GraphicsOptionViewModel("rx580-performance", "RX580 PERFORMANCE",
                    "720p output, Title 2/3 scaling, low-cost effects, safe texture budget, conservative memory usage, supported frame generation."),
                new GraphicsOptionViewModel("rx580-balanced", "RX580 BALANCED",
                    "720p or 1664x936 output with the runtime's balanced quality defaults."),
                new GraphicsOptionViewModel("rx580-custom", "RX580 CUSTOM",
                    "Your own combination of the verified runtime options below.")
            };

            Resolutions = new ObservableCollection<GraphicsOptionViewModel>
            {
                new GraphicsOptionViewModel("1280x720", "1280 x 720", "Fastest - upstream default window size."),
                new GraphicsOptionViewModel("1664x936", "1664 x 936", "Middle step documented by the runtime."),
                new GraphicsOptionViewModel("1920x1080", "1920 x 1080", "Full output size - slower on RX 580.")
            };

            GraphicsLevels = new ObservableCollection<GraphicsOptionViewModel>
            {
                new GraphicsOptionViewModel("Performance", "Performance", "Lowest cost."),
                new GraphicsOptionViewModel("Balanced", "Balanced", "Runtime default middle ground."),
                new GraphicsOptionViewModel("Native", "Native", "Full quality.")
            };

            Upscalers = new ObservableCollection<GraphicsOptionViewModel>
            {
                new GraphicsOptionViewModel("Title23", "Title 2/3", "The game's own upscaler at 2/3 size. Fastest - upstream recommendation."),
                new GraphicsOptionViewModel("TitleNative", "Title Native", "Full size, sharper, slower."),
                new GraphicsOptionViewModel("Fsr", "FSR Quality (0.67x)",
                    "AMD FSR. Upstream notes: always runs at 1920x1080 and is much slower on an RX 580.")
            };

            RebuildFrameGeneration();
            RebuildFrameGenTargets();

            SelectProfileCommand = new RelayCommand(o =>
            {
                if (o is GraphicsOptionViewModel option && option.IsEnabled)
                {
                    SelectedProfileId = option.Value;
                }
            });
            SelectResolutionCommand = new RelayCommand(o => SelectFrom(Resolutions, o, v => Active.OutputResolution = v));
            SelectGraphicsLevelCommand = new RelayCommand(o => SelectFrom(GraphicsLevels, o, v => Active.GraphicsProfile = v));
            SelectUpscalerCommand = new RelayCommand(o => SelectFrom(Upscalers, o, v => Active.Upscaler = v));
            SelectFrameGenCommand = new RelayCommand(o => SelectFrom(FrameGenerationOptions, o, v =>
            {
                if (v != "Off" && !FrameGenerationConfirmed())
                {
                    return;
                }
                Active.FrameGeneration = v;
            }));
            SelectFrameGenTargetCommand = new RelayCommand(o => SelectFrom(FrameGenTargets, o, v => Active.FrameGenerationTarget = v));

            LoadFromSettings();
        }

        public RelayCommand SelectProfileCommand { get; }
        public RelayCommand SelectResolutionCommand { get; }
        public RelayCommand SelectGraphicsLevelCommand { get; }
        public RelayCommand SelectUpscalerCommand { get; }
        public RelayCommand SelectFrameGenCommand { get; }
        public RelayCommand SelectFrameGenTargetCommand { get; }

        public ObservableCollection<GraphicsOptionViewModel> Profiles { get; private set; }
        public ObservableCollection<GraphicsOptionViewModel> Resolutions { get; private set; }
        public ObservableCollection<GraphicsOptionViewModel> GraphicsLevels { get; private set; }
        public ObservableCollection<GraphicsOptionViewModel> Upscalers { get; private set; }
        public ObservableCollection<GraphicsOptionViewModel> FrameGenerationOptions { get; private set; }
        public ObservableCollection<GraphicsOptionViewModel> FrameGenTargets { get; private set; }

        /// <summary>The configuration currently being edited (stored per runtime version).</summary>
        public GtaGraphicsProfile Active
        {
            get => _active;
            private set
            {
                if (Set(ref _active, value))
                {
                    SyncAllSelections();
                }
            }
        }

        public string SaveHint
        {
            get => _saveHint;
            private set => Set(ref _saveHint, value);
        }

        public string RuntimeGateText
        {
            get => _runtimeGateText;
            private set => Set(ref _runtimeGateText, value);
        }

        public string HandoffNote =>
            "MANJAR stores this configuration per runtime version. Apply the same values inside the Old Wolf launcher " +
            "(it owns the real settings). MANJAR never writes into Old Wolf's files.";

        private string SelectedProfileId
        {
            get => ServiceHub.Settings.Current.Gta.SelectedGtaProfile;
            set
            {
                ServiceHub.Settings.Current.Gta.SelectedGtaProfile = value;
                ApplyProfileDefaults(value);
                SyncAllSelections();
                Save();
            }
        }

        private void ApplyProfileDefaults(string profileId)
        {
            switch (profileId)
            {
                case "rx580-performance":
                    Active.OutputResolution = "1280x720";
                    Active.GraphicsProfile = "Performance";
                    Active.Upscaler = "Title23";
                    Active.FrameGeneration = "Off"; // explicit opt-in only, even in the fast profile
                    Active.FrameGenerationTarget = "Auto";
                    break;
                case "rx580-balanced":
                    Active.OutputResolution = "1280x720";
                    Active.GraphicsProfile = "Balanced";
                    Active.Upscaler = "Title23";
                    break;
                case "rx580-custom":
                    // keep current values
                    break;
            }
            Save();
        }

        private void RebuildFrameGeneration()
        {
            var report = ServiceHub.OldWolf?.Detect();
            var supported = report != null && report.SupportsFrameGeneration;
            var version = report != null && report.DetectedVersion != null ? report.DetectedVersion : "";

            RuntimeGateText = supported
                ? "Frame generation is documented for the installed Old Wolf v" + version + ". Experimental: costs about 2 ms per generated frame on RX 580; real FPS and input latency stay the same (upstream v0.3.1 notes)."
                : "Frame generation is NOT offered: it requires Old Wolf v0.3.1 or newer" +
                  (report != null && report.Status != OldWolfStatus.NotInstalled ? " (installed: v" + (version ?? "unknown") + ")" : " (Old Wolf not installed)") +
                  ". MANJAR will not fake a toggle.";

            FrameGenerationOptions = new ObservableCollection<GraphicsOptionViewModel>
            {
                new GraphicsOptionViewModel("Off", "Off", "No frame generation. Safest."),
                new GraphicsOptionViewModel("2x", "2X", "Generates one in-between frame per rendered frame.", supported,
                    supported ? null : "Requires Old Wolf v0.3.1+"),
                new GraphicsOptionViewModel("3x", "3X", "Generates two in-between frames per rendered frame.", supported,
                    supported ? null : "Requires Old Wolf v0.3.1+")
            };
            Raise(nameof(FrameGenerationOptions));
        }

        private void RebuildFrameGenTargets()
        {
            FrameGenTargets = new ObservableCollection<GraphicsOptionViewModel>
            {
                new GraphicsOptionViewModel("Auto", "Auto", "iGPU if present, otherwise the graphics card (v0.3.1+)."),
                new GraphicsOptionViewModel("Igpu", "Intel iGPU", "Runs frame generation on integrated graphics."),
                new GraphicsOptionViewModel("Gpu", "Graphics card", "Runs frame generation on the RX 580 itself.")
            };
        }

        private bool FrameGenerationConfirmed()
        {
            return ServiceHub.Dialogs.Confirm("Enable frame generation (experimental)",
                "Frame generation displays interpolated frames. Real rendered FPS stays the same and the feature is experimental. " +
                "You must enable it inside Old Wolf for it to take effect.\n\nEnable the 2X/3X option in your stored configuration?",
                "Enable");
        }

        private void LoadFromSettings()
        {
            var settings = ServiceHub.Settings.Current;
            var profileId = settings.Gta.SelectedGtaProfile ?? "rx580-performance";

            // The stored configuration is keyed per runtime version; reuse when possible.
            var stored = settings.Gta.GraphicsProfiles != null
                ? settings.Gta.GraphicsProfiles.FirstOrDefault(p => p.RuntimeVersion == settings.Gta.InstalledRuntimeVersion)
                : null;
            Active = stored ?? new GtaGraphicsProfile
            {
                Id = "current",
                RuntimeVersion = settings.Gta.InstalledRuntimeVersion ?? "",
                OutputResolution = "1280x720",
                GraphicsProfile = "Performance",
                Upscaler = "Title23",
                FrameGeneration = "Off",
                FrameGenerationTarget = "Auto"
            };

            // Honour the honest capability gates from the installed runtime.
            var fgEnabled = OldWolfCapabilities.SupportsFrameGeneration(settings.Gta.InstalledRuntimeVersion);
            foreach (var option in FrameGenerationOptions.Where(o => o.Value != "Off"))
            {
                option.IsEnabled = fgEnabled;
            }

            SelectedProfileId = profileId;
            SyncAllSelections();
        }

        private void SyncAllSelections()
        {
            var active = Active;
            if (active == null)
            {
                return;
            }
            foreach (var p in Profiles)
            {
                p.Selected = p.Value == (ServiceHub.Settings.Current.Gta.SelectedGtaProfile ?? "");
            }
            SyncSelection(Resolutions, active.OutputResolution);
            SyncSelection(GraphicsLevels, active.GraphicsProfile);
            SyncSelection(Upscalers, active.Upscaler);
            SyncSelection(FrameGenerationOptions, active.FrameGeneration);
            SyncSelection(FrameGenTargets, active.FrameGenerationTarget);
        }

        private static void SyncSelection(ObservableCollection<GraphicsOptionViewModel> options, string value)
        {
            foreach (var option in options)
            {
                option.Selected = string.Equals(option.Value, value, StringComparison.OrdinalIgnoreCase);
            }
        }

        private void SelectFrom(ObservableCollection<GraphicsOptionViewModel> options, object parameter, Action<string> apply)
        {
            if (parameter is GraphicsOptionViewModel option && option.IsEnabled && Active != null)
            {
                apply(option.Value);
                SyncSelection(options, option.Value);
                Save();
            }
        }

        private void Save()
        {
            var settings = ServiceHub.Settings.Current;
            if (Active != null)
            {
                Active.RuntimeVersion = settings.Gta.InstalledRuntimeVersion ?? "";
                settings.Gta.GraphicsProfiles = settings.Gta.GraphicsProfiles ?? new System.Collections.Generic.List<GtaGraphicsProfile>();
                settings.Gta.GraphicsProfiles.RemoveAll(p => p.RuntimeVersion == Active.RuntimeVersion);
                settings.Gta.GraphicsProfiles.Add(Active);
            }
            try
            {
                ServiceHub.Settings.Save(settings);
                SaveHint = "Configuration stored. Apply the same values inside Old Wolf - MANJAR never edits its files.";
            }
            catch (Exception ex)
            {
                ServiceHub.Log.Error("graphics", "Saving graphics configuration failed.", ex);
                SaveHint = "Saving failed - see logs.";
            }
        }
    }
}
