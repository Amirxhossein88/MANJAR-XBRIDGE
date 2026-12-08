using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.Compatibility;

namespace ManjarXBridge.App.ViewModels
{
    public sealed class CompatibilityViewModel : ViewModelBase
    {
        private ObservableCollection<ProviderDescriptor> _providers = new ObservableCollection<ProviderDescriptor>();
        private string _summaryText = "";

        public CompatibilityViewModel()
        {
            RefreshCommand = new Core.Mvvm.RelayCommand(Rebuild);
            Rebuild();
        }

        public Core.Mvvm.RelayCommand RefreshCommand { get; }

        public ObservableCollection<ProviderDescriptor> Providers
        {
            get => _providers;
            private set => Set(ref _providers, value);
        }

        public string SummaryText
        {
            get => _summaryText;
            private set => Set(ref _summaryText, value);
        }

        public ObservableCollection<RoadmapItem> Roadmap { get; } = new ObservableCollection<RoadmapItem>
        {
            new RoadmapItem { Version = "v0.2+", Title = "FidelityFX Super Resolution (upscaling)", Detail = "Runtime detected under engines/fsr - already wired for availability reporting." },
            new RoadmapItem { Version = "v0.3+", Title = "Game runtime hosting (IGameRuntime)", Detail = "External compatibility runtimes, hosted out-of-process and kept separate from the launcher." },
            new RoadmapItem { Version = "v0.4+", Title = "Shader translation (IShaderTranslationProvider)", Detail = "Pluggable shader translation layer, verified against upstream repos and licenses before any integration." },
            new RoadmapItem { Version = "v0.5+", Title = "Mesh shader emulation (IMeshShaderEmulationProvider)", Detail = "Primary target: AMD Polaris (GCN 4) GPUs without hardware mesh shading." },
            new RoadmapItem { Version = "v0.5+", Title = "Low-end GPU rendering paths (IGPUCompatibilityProvider)", Detail = "Opt-in, hardware-detected rendering workarounds for older adapters." },
            new RoadmapItem { Version = "v0.6+", Title = "Frame generation (IFrameGenerationProvider)", Detail = "Planned after upscaling lands, to protect latency and stability." }
        };

        public override void OnNavigatedTo()
        {
            base.OnNavigatedTo();
            Rebuild();
        }

        private void Rebuild()
        {
            var descriptors = ServiceHub.Compatibility.BuildDescriptors();
            Providers = new ObservableCollection<ProviderDescriptor>(descriptors);
            var available = descriptors.Count(d => d.Status == ProviderStatus.Available);
            var notInstalled = descriptors.Count(d => d.Status == ProviderStatus.NotInstalled);
            var notImplemented = descriptors.Count(d => d.Status == ProviderStatus.NotImplemented);
            SummaryText = available + " available, " + notInstalled + " not installed, " + notImplemented +
                          " not implemented. Statuses are reported honestly; nothing is simulated.";
        }

        public sealed class RoadmapItem
        {
            public string Version { get; set; }
            public string Title { get; set; }
            public string Detail { get; set; }
        }
    }
}
