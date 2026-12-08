using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.Core.Detection;
using ManjarXBridge.Core.Hardware;
using ManjarXBridge.Core.Helpers;
using ManjarXBridge.Core.Mvvm;

namespace ManjarXBridge.App.ViewModels
{
    /// <summary>One labeled row in the system info tables.</summary>
    public sealed class InfoRow
    {
        public string Label { get; set; }
        public string Value { get; set; } = "Unknown";
        public string Source { get; set; }
        public ConfidenceLevel? Confidence { get; set; }
        public string Note { get; set; }

        public static InfoRow FromDetected(string label, DetectedValue<string> value, string note = null)
        {
            if (value == null)
            {
                return new InfoRow { Label = label };
            }
            return new InfoRow
            {
                Label = label,
                Value = value.Display,
                Source = value.Source,
                Confidence = value.Confidence,
                Note = note
            };
        }

        public static InfoRow FromDetectedInt(string label, DetectedValue<int> value)
        {
            if (value == null || !value.HasValue)
            {
                return new InfoRow { Label = label, Source = value?.Source };
            }
            return new InfoRow { Label = label, Value = value.Display, Source = value.Source, Confidence = value.Confidence };
        }

        public static InfoRow FromDetectedDouble(string label, DetectedValue<double> value, Func<double, string> format)
        {
            if (value == null || !value.HasValue)
            {
                return new InfoRow { Label = label, Source = value?.Source };
            }
            return new InfoRow
            {
                Label = label,
                Value = format(value.Value),
                Source = value.Source,
                Confidence = value.Confidence
            };
        }

        public static InfoRow FromDetectedLong(string label, DetectedValue<long> value, Func<long, string> format)
        {
            if (value == null || !value.HasValue)
            {
                return new InfoRow { Label = label, Source = value?.Source };
            }
            return new InfoRow
            {
                Label = label,
                Value = format(value.Value),
                Source = value.Source,
                Confidence = value.Confidence
            };
        }

        public static InfoRow Plain(string label, string value, string source)
        {
            return new InfoRow { Label = label, Value = value, Source = source, Confidence = ConfidenceLevel.High };
        }
    }

    public sealed class InfoSection
    {
        public string Title { get; set; }
        public List<InfoRow> Rows { get; set; } = new List<InfoRow>();
    }

    public sealed class SystemInfoViewModel : ViewModelBase
    {
        private List<InfoSection> _sections = new List<InfoSection>();
        private bool _isRefreshing;
        private string _snapshotText = "-";

        public SystemInfoViewModel()
        {
            RefreshCommand = new AsyncRelayCommand(() => RefreshAsync());
            ServiceHub.SystemState.SnapshotUpdated += snapshot => Build(snapshot);
        }

        public AsyncRelayCommand RefreshCommand { get; }

        public List<InfoSection> Sections
        {
            get => _sections;
            private set => Set(ref _sections, value);
        }

        public bool IsRefreshing
        {
            get => _isRefreshing;
            private set => Set(ref _isRefreshing, value);
        }

        public string SnapshotText
        {
            get => _snapshotText;
            private set => Set(ref _snapshotText, value);
        }

        public override void OnNavigatedTo()
        {
            base.OnNavigatedTo();
            var snapshot = ServiceHub.SystemState.LatestSnapshot;
            if (snapshot == null)
            {
                _ = RefreshAsync();
            }
            else
            {
                Build(snapshot);
            }
        }

        private async Task RefreshAsync()
        {
            if (IsRefreshing)
            {
                return;
            }
            IsRefreshing = true;
            try
            {
                var snapshot = await ServiceHub.SystemState.RefreshAsync();
                if (snapshot != null)
                {
                    Build(snapshot);
                }
            }
            finally
            {
                IsRefreshing = false;
            }
        }

        private void Build(HardwareSnapshot snapshot)
        {
            var sections = new List<InfoSection>();

            var cpu = snapshot.Cpu ?? CpuInfo.Unknown();
            sections.Add(new InfoSection
            {
                Title = "Processor",
                Rows = new List<InfoRow>
                {
                    InfoRow.FromDetected("Processor name", cpu.Name),
                    InfoRow.FromDetectedInt("Physical cores", cpu.PhysicalCores),
                    InfoRow.FromDetectedInt("Logical processors", cpu.LogicalProcessors),
                    InfoRow.FromDetectedDouble("Max clock", cpu.MaxClockMHz, v => Math.Round(v) + " MHz"),
                    InfoRow.FromDetectedDouble("Utilization (snapshot)", cpu.UtilizationPercent, v => Math.Round(v, 1) + "%")
                }
            });

            if (snapshot.Gpus.Count == 0)
            {
                sections.Add(new InfoSection
                {
                    Title = "Graphics adapters",
                    Rows = new List<InfoRow> { InfoRow.Plain("GPU", "Unknown", "WMI: Win32_VideoController") }
                });
            }
            else
            {
                for (int i = 0; i < snapshot.Gpus.Count; i++)
                {
                    var gpu = snapshot.Gpus[i];
                    var title = snapshot.Gpus.Count > 1 ? "Graphics adapter " + (i + 1) : "Graphics adapter";
                    sections.Add(new InfoSection
                    {
                        Title = title,
                        Rows = new List<InfoRow>
                        {
                            InfoRow.FromDetected("GPU model", gpu.Name),
                            InfoRow.FromDetected("Manufacturer", gpu.Manufacturer),
                            InfoRow.FromDetected("Driver version", gpu.DriverVersion),
                            InfoRow.FromDetected("Driver date", gpu.DriverDate),
                            InfoRow.FromDetectedLong("VRAM", gpu.VramBytes, v => ByteFormatter.FormatGigabytes(v)),
                            InfoRow.FromDetected("Adapter status", gpu.Status, gpu.VramNote)
                        }
                    });
                }
            }

            var memory = snapshot.Memory ?? MemoryInfo.Unknown();
            sections.Add(new InfoSection
            {
                Title = "Memory",
                Rows = new List<InfoRow>
                {
                    InfoRow.FromDetectedLong("Total RAM", memory.TotalBytes, v => ByteFormatter.FormatGigabytes(v)),
                    InfoRow.FromDetectedLong("Available RAM", memory.AvailableBytes, v => ByteFormatter.FormatGigabytes(v)),
                    InfoRow.Plain("Used RAM",
                        memory.UsedBytes.HasValue ? ByteFormatter.FormatGigabytes(memory.UsedBytes.Value) : "Unknown",
                        "Computed from WMI values")
                }
            });

            var os = snapshot.Os ?? OsInfo.Unknown();
            sections.Add(new InfoSection
            {
                Title = "Operating system",
                Rows = new List<InfoRow>
                {
                    InfoRow.FromDetected("Windows edition", os.Edition),
                    InfoRow.FromDetected("Windows version", os.Version),
                    InfoRow.FromDetected("Build number", os.Build),
                    InfoRow.FromDetected("Architecture", os.Architecture)
                }
            });

            var storage = new InfoSection { Title = "Storage (fixed drives)" };
            if (snapshot.Drives.Count == 0)
            {
                storage.Rows.Add(InfoRow.Plain("Drives", "Unknown", "WMI: Win32_LogicalDisk"));
            }
            else
            {
                foreach (var drive in snapshot.Drives)
                {
                    storage.Rows.Add(new InfoRow
                    {
                        Label = drive.Letter + (string.IsNullOrWhiteSpace(drive.Label) ? "" : " (" + drive.Label + ")"),
                        Value = ByteFormatter.FormatBytes(drive.FreeBytes) + " free of " + ByteFormatter.FormatBytes(drive.TotalBytes),
                        Source = drive.Source,
                        Confidence = ConfidenceLevel.High
                    });
                }
            }
            sections.Add(storage);

            if (snapshot.Errors.Count > 0)
            {
                sections.Add(new InfoSection
                {
                    Title = "Detection warnings",
                    Rows = snapshot.Errors.Select(e => new InfoRow { Label = "Warning", Value = e, Source = "Detection engine" }).ToList()
                });
            }

            Sections = sections;
            SnapshotText = "Captured " + snapshot.CapturedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") +
                           " in " + snapshot.DetectionMs + " ms via " + snapshot.DetectionPipeline;
        }
    }
}
