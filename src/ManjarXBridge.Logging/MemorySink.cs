using System.Collections.Generic;

namespace ManjarXBridge.Logging
{
    /// <summary>In-memory ring buffer used by the Logs page for live tailing and fast refresh.</summary>
    public sealed class MemorySink : ILogSink
    {
        private readonly object _lock = new object();
        private readonly Queue<LogEvent> _events = new Queue<LogEvent>();

        public int Capacity { get; }

        public MemorySink(int capacity = 1000)
        {
            Capacity = capacity;
        }

        public void Emit(LogEvent logEvent)
        {
            lock (_lock)
            {
                _events.Enqueue(logEvent);
                while (_events.Count > Capacity)
                {
                    _events.Dequeue();
                }
            }
        }

        public IReadOnlyList<LogEvent> Snapshot()
        {
            lock (_lock)
            {
                return new List<LogEvent>(_events);
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _events.Clear();
            }
        }
    }
}
