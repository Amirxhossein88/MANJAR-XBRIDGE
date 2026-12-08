using System;
using System.Diagnostics;
using System.Threading;

namespace ManjarXBridge.Hardware
{
    /// <summary>
    /// Reads total CPU utilization from the standard Processor performance counter.
    /// Degrades gracefully to "unknown" on systems without the counter.
    /// </summary>
    public sealed class CpuUsageMonitor : IDisposable
    {
        private readonly object _lock = new object();
        private PerformanceCounter _counter;
        private bool _failed;
        private double? _lastValue;
        private DateTime _lastReadUtc = DateTime.MinValue;

        public double? ReadNow()
        {
            lock (_lock)
            {
                if (_failed)
                {
                    return _lastValue;
                }
                try
                {
                    if (_counter == null)
                    {
                        _counter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                        _counter.NextValue(); // prime the counter
                        return null;
                    }

                    var now = DateTime.UtcNow;
                    if ((now - _lastReadUtc).TotalMilliseconds < 300 && _lastValue.HasValue)
                    {
                        return _lastValue;
                    }

                    // A meaningful value needs a short interval between samples.
                    if ((now - _lastReadUtc).TotalMilliseconds < 900)
                    {
                        Thread.Sleep(200);
                    }
                    var value = (double)_counter.NextValue();
                    _lastReadUtc = DateTime.UtcNow;
                    if (value >= 0)
                    {
                        _lastValue = value;
                    }
                    return _lastValue;
                }
                catch
                {
                    _failed = true;
                    return _lastValue;
                }
            }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                if (_counter != null)
                {
                    try { _counter.Dispose(); } catch { }
                    _counter = null;
                }
            }
        }
    }
}
