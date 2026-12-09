using System;
using System.Collections.ObjectModel;
using System.Linq;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.Core.Helpers;
using ManjarXBridge.Core.Mvvm;
using ManjarXBridge.GtaSupport.GtaGame;
using ManjarXBridge.GtaSupport.Memory;

namespace ManjarXBridge.App.ViewModels
{
    /// <summary>One validation row in the GTA VI Setup page.</summary>
    public sealed class GameCheckItemViewModel : ObservableObject
    {
        public string Name { get; }
        public bool Passed { get; }
        public bool IsKnown { get; }
        public string Detail { get; }
        public string ResultText => Passed ? "OK" : (IsKnown ? "PROBLEM" : "Unknown");

        public GameCheckItemViewModel(GameCheckItem item)
        {
            Name = item.Name;
            Passed = item.Passed;
            IsKnown = item.IsKnown;
            Detail = item.Detail;
        }
    }

    /// <summary>One memory advisor finding.</summary>
    public sealed class MemoryFindingViewModel : ObservableObject
    {
        public string Level { get; }
        public string Title { get; }
        public string Detail { get; }

        public MemoryFindingViewModel(MemoryFinding finding)
        {
            Level = finding.Level;
            Title = finding.Title;
            Detail = finding.Detail;
        }
    }

    /// <summary>GTA VI Setup: installation folder validation, install health, memory advisor.</summary>
    public sealed class GtaSetupViewModel : ViewModelBase
    {
        private GtaGameReport _report;
        private ObservableCollection<GameCheckItemViewModel> _checks =
            new ObservableCollection<GameCheckItemViewModel>();
        private ObservableCollection<MemoryFindingViewModel> _findings =
            new ObservableCollection<MemoryFindingViewModel>();
        private string _memorySummaryText = "";
        private string _pageFileText = "";
        private string _actionHint = "";

        public GtaSetupViewModel()
        {
            BrowseFolderCommand = new RelayCommand(BrowseFolder);
            ClearFolderCommand = new RelayCommand(ClearFolder);
            RevalidateCommand = new RelayCommand(RefreshAll);
        }

        public RelayCommand BrowseFolderCommand { get; }
        public RelayCommand ClearFolderCommand { get; }
        public RelayCommand RevalidateCommand { get; }

        public GtaGameReport Report
        {
            get => _report;
            private set
            {
                if (Set(ref _report, value))
                {
                    Checks = new ObservableCollection<GameCheckItemViewModel>(
                        value.Checks.Select(c => new GameCheckItemViewModel(c)));
                    Raise(nameof(FolderText));
                    Raise(nameof(ExecutableText));
                    Raise(nameof(RuntimeCompatText));
                    Raise(nameof(ShaderPrepText));
                    Raise(nameof(SsdText));
                }
            }
        }

        public ObservableCollection<GameCheckItemViewModel> Checks
        {
            get => _checks;
            private set => Set(ref _checks, value);
        }

        public ObservableCollection<MemoryFindingViewModel> Findings
        {
            get => _findings;
            private set => Set(ref _findings, value);
        }

        public string FolderText => string.IsNullOrWhiteSpace(Report?.GameFolder)
            ? "No folder selected"
            : Report.GameFolder;

        public string ExecutableText
        {
            get
            {
                var report = Report;
                if (report == null || string.IsNullOrWhiteSpace(report.GameFolder))
                {
                    return Configuration.GtaSettings.GameExecutableName + " - not checked yet";
                }
                return report.ExecutableFound
                    ? Configuration.GtaSettings.GameExecutableName + " found (" +
                      (report.ExecutableSizeBytes.HasValue ? ByteFormatter.FormatBytes(report.ExecutableSizeBytes.Value) : "size unknown") + ")"
                    : Configuration.GtaSettings.GameExecutableName + " NOT found in the selected folder";
            }
        }

        public string RuntimeCompatText => Report?.RuntimeCompatibilityNote ?? "Run a system refresh first.";

        public string ShaderPrepText => Report?.ShaderPreparationStatus ?? "";

        public string SsdText
        {
            get
            {
                var report = Report;
                if (report == null || !report.GameDriveFreeBytes.HasValue)
                {
                    return "Drive facts could not be read yet.";
                }
                var media = report.GameDriveMediaType ?? "type unknown";
                return Math.Round(report.GameDriveFreeBytes.Value / (1024.0 * 1024 * 1024), 1) + " GB free on the game drive (" + media + ")." +
                       (media == "HDD" ? " The upstream runtime documents an HDD mode - an SSD is strongly recommended." : "");
            }
        }

        public string MemorySummaryText
        {
            get => _memorySummaryText;
            private set => Set(ref _memorySummaryText, value);
        }

        public string PageFileText
        {
            get => _pageFileText;
            private set => Set(ref _pageFileText, value);
        }

        public string ActionHint
        {
            get => _actionHint;
            private set => Set(ref _actionHint, value);
        }

        public override void OnNavigatedTo()
        {
            base.OnNavigatedTo();
            RefreshAll();
        }

        private void BrowseFolder()
        {
            var folder = ServiceHub.Dialogs.PickFolder();
            if (!string.IsNullOrWhiteSpace(folder))
            {
                ServiceHub.GtaInstallation.SetGameFolder(folder);
                ActionHint = "";
            }
            RefreshAll();
        }

        private void ClearFolder()
        {
            ServiceHub.GtaInstallation.SetGameFolder("");
            RefreshAll();
        }

        private void RefreshAll()
        {
            Report = ServiceHub.GtaInstallation.Validate();

            var facts = ServiceHub.MemoryStatus.ReadFresh();
            var findings = MemoryAdvisor.Evaluate(facts);
            Findings = new ObservableCollection<MemoryFindingViewModel>(
                findings.Select(f => new MemoryFindingViewModel(f)));

            var kernel = facts.KernelStatus;
            if (kernel != null && kernel.IsValid)
            {
                var gb = 1024.0 * 1024 * 1024;
                MemorySummaryText = Math.Round(kernel.TotalPhysBytes / gb, 1) + " GB physical RAM, " +
                                    Math.Round(kernel.AvailPhysBytes / gb, 1) + " GB available, " +
                                    Math.Round(kernel.CommitChargeBytes / gb, 1) + " GB commit / " +
                                    Math.Round(kernel.CommitLimitBytes / gb, 1) + " GB limit.";
            }
            else
            {
                MemorySummaryText = "Kernel memory status unavailable on this system.";
            }

            PageFileText = facts.PageFiles.Count == 0
                ? "No page file detected."
                : string.Join("\n", facts.PageFiles.Select(p =>
                    p.Path + " - " + p.CurrentSizeMb + " MB allocated, peak " + p.PeakUsageMb + " MB" +
                    (p.SystemManaged ? " (system-managed)" : "")));
        }
    }

    /// <summary>Page File Advisor notes exposed to the page.</summary>
    public static class PageFileAdvisorNotes
    {
        public static ObservableCollection<string> Notes { get; } =
            new ObservableCollection<string>(MemoryAdvisor.GetPageFileAdvisorNotes());
    }
}
