using System;
using System.Threading.Tasks;
using ManjarXBridge.Core.Hardware;
using ManjarXBridge.Core.Launcher;
using ManjarXBridge.Logging;

namespace ManjarXBridge.App.Services
{
    /// <summary>
    /// Holds the latest hardware snapshot, de-duplicates concurrent refreshes
    /// and pushes totals into the metrics service.
    /// </summary>
    public sealed class SystemStateService
    {
        private readonly IHardwareDetectionService _detection;
        private readonly ISystemMetricsService _metrics;
        private readonly ILogger _logger;
        private int _refreshing;

        public HardwareSnapshot LatestSnapshot { get; private set; }

        public event Action<HardwareSnapshot> SnapshotUpdated;

        public SystemStateService(IHardwareDetectionService detection, ISystemMetricsService metrics, ILogger logger)
        {
            _detection = detection;
            _metrics = metrics;
            _logger = logger;
        }

        public async Task<HardwareSnapshot> RefreshAsync()
        {
            if (System.Threading.Interlocked.Exchange(ref _refreshing, 1) == 1)
            {
                return LatestSnapshot;
            }
            try
            {
                var snapshot = await _detection.DetectAsync().ConfigureAwait(true);
                LatestSnapshot = snapshot;
                if (snapshot.Memory != null && snapshot.Memory.TotalBytes != null && snapshot.Memory.TotalBytes.HasValue)
                {
                    _metrics.SetTotalRamBytes(snapshot.Memory.TotalBytes.Value);
                }
                SnapshotUpdated?.Invoke(snapshot);
                return snapshot;
            }
            catch (Exception ex)
            {
                _logger?.Error("state", "Hardware refresh failed.", ex);
                return LatestSnapshot;
            }
            finally
            {
                System.Threading.Interlocked.Exchange(ref _refreshing, 0);
            }
        }
    }

    /// <summary>
    /// UI ticker: pushes live metrics and the selected game's process status onto the UI thread.
    /// </summary>
    public sealed class LiveTickService
    {
        private readonly ISystemMetricsService _metrics;
        private readonly IGameLaunchService _launcher;
        private readonly Func<ManjarXBridge.Core.Games.GameEntry> _gameProvider;
        private readonly System.Threading.SynchronizationContext _context;
        private System.Windows.Threading.DispatcherTimer _timer;
        private int _busy;

        public event Action<Core.Hardware.MetricSample> MetricsSampled;
        public event Action<Core.Launcher.GameProcessStatus> GameStatusSampled;

        public LiveTickService(ISystemMetricsService metrics, IGameLaunchService launcher,
            Func<ManjarXBridge.Core.Games.GameEntry> gameProvider)
        {
            _metrics = metrics;
            _launcher = launcher;
            _gameProvider = gameProvider;
            _context = System.Threading.SynchronizationContext.Current ?? new System.Threading.SynchronizationContext();
        }

        public void Start(int intervalSeconds = 2)
        {
            if (_timer != null)
            {
                return;
            }
            _timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(Math.Max(1, intervalSeconds))
            };
            _timer.Tick += async (s, e) => await TickAsync();
            _timer.Start();
        }

        public void Stop()
        {
            if (_timer != null)
            {
                _timer.Stop();
                _timer = null;
            }
        }

        private async System.Threading.Tasks.Task TickAsync()
        {
            if (System.Threading.Interlocked.Exchange(ref _busy, 1) == 1)
            {
                return;
            }
            try
            {
                var sample = await _metrics.ReadAsync().ConfigureAwait(true);
                _context.Post(_ => MetricsSampled?.Invoke(sample), null);

                var game = _gameProvider();
                if (game != null)
                {
                    var status = _launcher.GetProcessStatus(game);
                    _context.Post(_ => GameStatusSampled?.Invoke(status), null);
                }
            }
            catch
            {
            }
            finally
            {
                System.Threading.Interlocked.Exchange(ref _busy, 0);
            }
        }
    }
}
