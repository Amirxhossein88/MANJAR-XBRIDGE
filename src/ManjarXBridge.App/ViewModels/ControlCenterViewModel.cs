using System;
using System.ComponentModel;
using System.Windows.Input;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.App.Models;
using ManjarXBridge.Configuration;
using ManjarXBridge.Core.Mvvm;
using ManjarXBridge.GtaSupport.Gpu;
using ManjarXBridge.GtaSupport.Runtime;

namespace ManjarXBridge.App.ViewModels
{
    /// <summary>
    /// Two-way audio settings proxy: writes go straight to AppSettings.Audio and
    /// persist immediately. Keeps the Control Center sliders simple.
    /// </summary>
    public sealed class AudioSettingsProxy : ObservableObject
    {
        private readonly AudioSettings _settings;

        public AudioSettingsProxy(AudioSettings settings)
        {
            _settings = settings;
        }

        private void Changed([System.Runtime.CompilerServices.CallerMemberName] string name = null)
        {
            Raise(name);
            ServiceHub.Audio.UpdateSettings(_settings);
            ServiceHub.Settings.Save(ServiceHub.Settings.Current);
        }

        public int MasterVolume
        {
            get => _settings.MasterVolume;
            set { _settings.MasterVolume = value; Changed(); }
        }

        public int InterfaceVolume
        {
            get => _settings.InterfaceVolume;
            set { _settings.InterfaceVolume = value; Changed(); }
        }

        public int AmbientVolume
        {
            get => _settings.AmbientVolume;
            set { _settings.AmbientVolume = value; Changed(); }
        }

        public bool MuteAll
        {
            get => _settings.MuteAll;
            set { _settings.MuteAll = value; Changed(); }
        }

        public bool EnableInterfaceSounds
        {
            get => _settings.EnableInterfaceSounds;
            set { _settings.EnableInterfaceSounds = value; Changed(); }
        }

        public bool EnableAmbientAudio
        {
            get => _settings.EnableAmbientAudio;
            set { _settings.EnableAmbientAudio = value; Changed(); }
        }
    }

    /// <summary>
    /// Control Center overlay: quick console-style access to runtime, GPU, memory,
    /// audio, fullscreen, controller, profile, logs and exit. Values are real.
    /// </summary>
    public sealed class ControlCenterViewModel : ViewModelBase
    {
        private bool _fullscreenOn;

        public ControlCenterViewModel()
        {
            Audio = new AudioSettingsProxy(ServiceHub.Settings.Current.Audio);
            FullscreenOn = ServiceHub.Settings.Current.Experience.StartInConsoleMode;
            Refresh();
        }

        public AudioSettingsProxy Audio { get; }

        public string RuntimeStatusText { get; private set; } = "Unknown";
        public StatusTone RuntimeTone { get; private set; } = StatusTone.Neutral;
        public string GpuCompatText { get; private set; } = "Checking...";
        public StatusTone GpuTone { get; private set; } = StatusTone.Neutral;
        public string RamText { get; private set; } = "Unknown";
        public string ControllerText { get; private set; } = "No controller";
        public StatusTone ControllerTone { get; private set; } = StatusTone.Neutral;
        public string ProfileText { get; private set; } = "RX580 PERFORMANCE";
        public bool LowEndModeOn { get; private set; }

        public bool FullscreenOn
        {
            get => _fullscreenOn;
            set
            {
                if (Set(ref _fullscreenOn, value))
                {
                    ServiceHub.Settings.Current.Experience.StartInConsoleMode = value;
                    ServiceHub.Settings.Save(ServiceHub.Settings.Current);
                    FullscreenRequested?.Invoke(this, value);
                }
            }
        }

        /// <summary>Set by the shell to actually enter/leave console mode.</summary>
        public event EventHandler<bool> FullscreenRequested;

        public void Refresh()
        {
            // Runtime status - real detect call wrapped defensively.
            try
            {
                var report = ServiceHub.OldWolf.Detect();
                if (report.Status == OldWolfStatus.Installed || report.Status == OldWolfStatus.UpdateAvailable)
                {
                    RuntimeStatusText = "Old Wolf " + report.DetectedVersion + (report.SupportsFrameGeneration ? " (frame gen)" : "");
                    RuntimeTone = StatusTone.Success;
                }
                else if (report.Status == OldWolfStatus.InstalledVersionUnknown)
                {
                    RuntimeStatusText = "Detected, version unknown";
                    RuntimeTone = StatusTone.Warning;
                }
                else
                {
                    RuntimeStatusText = "Not installed";
                    RuntimeTone = StatusTone.Neutral;
                }
            }
            catch
            {
                RuntimeStatusText = "Unknown";
                RuntimeTone = StatusTone.Neutral;
            }

            // GPU compatibility - from the real capability matrix.
            var snapshot = ServiceHub.SystemState.LatestSnapshot;
            if (snapshot != null && snapshot.Gpus != null && snapshot.Gpus.Count > 0 && snapshot.Gpus[0].Name != null)
            {
                var gpu = snapshot.Gpus[0];
                var polaris = PolarisCatalog.Identify(gpu.Name.Value, gpu.PnpDeviceId != null ? gpu.PnpDeviceId.Value : null);
                var generation = RuntimeCapabilityMatrix.ClassifyGpu(polaris.IsPolaris, polaris.NativeMeshShaderSupport, gpu.Name.Value);
                var verdict = RuntimeCapabilityMatrix.Evaluate(
                    RuntimeKind.OldWolf, generation, ServiceHub.Settings.Current.Gta.InstalledRuntimeVersion, true);
                GpuCompatText = verdict.Verdict == RuntimeVerdict.Supported ? "Compatible"
                    : verdict.Verdict == RuntimeVerdict.Experimental ? (polaris.IsPolaris ? "RX 580 / Polaris ready" : "Experimental")
                    : verdict.Verdict == RuntimeVerdict.Blocked ? "Incompatible" : "Unknown";
                GpuTone = verdict.Verdict == RuntimeVerdict.Supported ? StatusTone.Success
                    : verdict.Verdict == RuntimeVerdict.Experimental ? (polaris.IsPolaris ? StatusTone.Success : StatusTone.Warning)
                    : verdict.Verdict == RuntimeVerdict.Blocked ? StatusTone.Danger : StatusTone.Warning;
            }
            else
            {
                GpuCompatText = "Detecting...";
                GpuTone = StatusTone.Neutral;
            }

            // Memory - honest kernel values from the memory status service.
            var mem = ServiceHub.MemoryStatus.Latest;
            if (mem != null && mem.KernelStatus != null && mem.KernelStatus.IsValid)
            {
                RamText = (mem.KernelStatus.AvailPhysBytes / (1024.0 * 1024.0 * 1024.0)).ToString("0.0") + " GB free";
            }
            else
            {
                RamText = "Unknown";
            }

            ControllerText = ServiceHub.Controller.IsConnected
                ? "Connected (XInput)"
                : "Not connected";
            ControllerTone = ServiceHub.Controller.IsConnected ? StatusTone.Success : StatusTone.Neutral;

            ProfileText = ProfileName(ServiceHub.Settings.Current.Gta.SelectedGtaProfile);

            LowEndModeOn = ServiceHub.Settings.Current.Experience.LowEndVisualMode;

            Raise(nameof(RuntimeStatusText));
            Raise(nameof(RuntimeTone));
            Raise(nameof(GpuCompatText));
            Raise(nameof(GpuTone));
            Raise(nameof(RamText));
            Raise(nameof(ControllerText));
            Raise(nameof(ControllerTone));
            Raise(nameof(ProfileText));
            Raise(nameof(LowEndModeOn));
        }

        /// <summary>Refreshes live values every time the Control Center opens.</summary>
        public ICommand RefreshCommand => new RelayCommand(_ => Refresh());

        public static string ProfileName(string id)
        {
            switch (id)
            {
                case "rx580-balanced": return "RX580 BALANCED";
                case "rx580-custom": return "RX580 CUSTOM";
                default: return "RX580 PERFORMANCE";
            }
        }
    }
}
