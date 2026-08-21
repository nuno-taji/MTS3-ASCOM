using System;
using System.Collections.Concurrent;
using System.Threading;

namespace ASCOM.LocalServer.Support
{
    internal sealed class SupportIncidentPersistenceQueue : IDisposable
    {
        private const int DefaultCapacity = 8;

        private readonly object syncRoot =
            new object();

        private readonly SupportEventHistory history;
        private readonly SupportIncidentFileWriter writer;
        private readonly BlockingCollection<SupportEventRecord> queue;

        private Thread workerThread;
        private bool started;
        private bool disposed;

        internal SupportIncidentPersistenceQueue(
            SupportEventHistory history,
            SupportIncidentFileWriter writer)
            : this(
                history,
                writer,
                DefaultCapacity)
        {
        }

        internal SupportIncidentPersistenceQueue(
            SupportEventHistory history,
            SupportIncidentFileWriter writer,
            int capacity)
        {
            if (history == null)
            {
                throw new ArgumentNullException(
                    nameof(history));
            }

            if (writer == null)
            {
                throw new ArgumentNullException(
                    nameof(writer));
            }

            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(capacity));
            }

            this.history =
                history;

            this.writer =
                writer;

            queue =
                new BlockingCollection<SupportEventRecord>(
                    capacity);
        }

        internal bool TryEnqueue(
            SupportEventRecord incident)
        {
            if (incident == null)
            {
                throw new ArgumentNullException(
                    nameof(incident));
            }

            if (!string.Equals(
                    incident.Category,
                    "Incident",
                    StringComparison.Ordinal))
            {
                return false;
            }

            lock (syncRoot)
            {
                if (disposed)
                {
                    return false;
                }

                try
                {
                    return queue.TryAdd(
                        incident);
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
                catch (ObjectDisposedException)
                {
                    return false;
                }
            }
        }

        internal void Start()
        {
            lock (syncRoot)
            {
                if (disposed ||
                    started)
                {
                    return;
                }

                started =
                    true;

                workerThread =
                    new Thread(
                        RunWorker);

                workerThread.IsBackground =
                    true;

                workerThread.Name =
                    "MTS3-ASCOM Incident Persistence";

                workerThread.Start();
            }
        }

        public void Dispose()
        {
            Thread worker;

            lock (syncRoot)
            {
                if (disposed)
                {
                    return;
                }

                disposed =
                    true;

                try
                {
                    queue.CompleteAdding();
                }
                catch
                {
                    // Diagnostics shutdown must not interfere
                    // with Local Server cleanup.
                }

                worker =
                    workerThread;
            }

            if (worker != null &&
                !ReferenceEquals(
                    worker,
                    Thread.CurrentThread))
            {
                try
                {
                    worker.Join(
                        1000);
                }
                catch
                {
                    // Diagnostics shutdown must not interfere
                    // with Local Server cleanup.
                }
            }
        }

        private void RunWorker()
        {
            try
            {
                foreach (
                    SupportEventRecord incident
                    in queue.GetConsumingEnumerable())
                {
                    TryPersist(
                        incident);
                }
            }
            catch
            {
                // Persistence infrastructure failure must
                // remain isolated from mount control.
            }
        }

        private void TryPersist(
            SupportEventRecord incident)
        {
            try
            {
                SupportIncidentRapUp rapUp =
                    SupportIncidentRapUpFactory.Create(
                        history,
                        incident);

                writer.Write(
                    rapUp);
            }
            catch
            {
                // A diagnostics write failure must not stop
                // mount control or terminate the worker.
            }
        }
    }
}