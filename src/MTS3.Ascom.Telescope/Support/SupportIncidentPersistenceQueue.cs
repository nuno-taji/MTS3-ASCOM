using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace ASCOM.LocalServer.Support
{
    internal sealed class SupportIncidentPersistenceQueue : IDisposable
    {
        private const int DefaultCapacity = 8;

        private readonly object syncRoot =
            new object();

        private readonly SupportIncidentFileWriter writer;
        private readonly int capacity;

        private readonly BlockingCollection<PersistenceWorkItem> queue;

        private readonly BlockingCollection<PersistenceWorkItem> finalizationQueue;

        private readonly List<ActiveIncident> activeIncidents;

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

            this.writer =
                writer;

            this.capacity =
                capacity;

            queue =
                new BlockingCollection<PersistenceWorkItem>(
                    capacity);

            finalizationQueue =
                new BlockingCollection<PersistenceWorkItem>(
                    capacity);

            activeIncidents =
                new List<ActiveIncident>(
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

            var activeIncident =
                new ActiveIncident(
                    incident);

            var workItem =
                new PersistenceWorkItem(
                    activeIncident,
                    false);

            lock (syncRoot)
            {
                if (disposed)
                {
                    return false;
                }

                try
                {
                    if (!queue.TryAdd(
                            workItem))
                    {
                        return false;
                    }

                    if (activeIncidents.Count < capacity)
                    {
                        activeIncidents.Add(
                            activeIncident);
                    }

                    Monitor.Pulse(
                        syncRoot);

                    return true;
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

        internal bool TryRecordAfterContext(
            SupportEventRecord record)
        {
            if (record == null)
            {
                throw new ArgumentNullException(
                    nameof(record));
            }

            lock (syncRoot)
            {
                if (disposed ||
                    activeIncidents.Count == 0)
                {
                    return false;
                }

                bool accepted =
                    false;

                for (int index = 0;
                     index < activeIncidents.Count;
                     index++)
                {
                    ActiveIncident activeIncident =
                        activeIncidents[index];

                    if (ReferenceEquals(
                            record,
                            activeIncident.AfterContext.Incident))
                    {
                        continue;
                    }

                    if (activeIncident.AfterContext.TryAdd(
                            record))
                    {
                        accepted =
                            true;
                    }

                    TryQueueFinalizationLocked(
                        activeIncident);
                }

                return accepted;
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

                TryQueueShutdownFinalizationsLocked();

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

                try
                {
                    finalizationQueue.CompleteAdding();
                }
                catch
                {
                    // Diagnostics shutdown must not interfere
                    // with Local Server cleanup.
                }

                Monitor.PulseAll(
                    syncRoot);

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
                while (true)
                {
                    PersistenceWorkItem workItem;

                    lock (syncRoot)
                    {
                        while (
                            !queue.TryTake(
                                out workItem) &&
                            !finalizationQueue.TryTake(
                                out workItem))
                        {
                            if (disposed)
                            {
                                return;
                            }

                            Monitor.Wait(
                                syncRoot);
                        }
                    }

                    if (workItem.IsFinalization)
                    {
                        TryFinalize(
                            workItem.ActiveIncident,
                            workItem.AllowPartialAfterContext);
                    }
                    else
                    {
                        TryPersistInitial(
                            workItem.ActiveIncident);
                    }
                }
            }
            catch
            {
                // Persistence infrastructure failure must
                // remain isolated from mount control.
            }
        }

        private void TryPersistInitial(
            ActiveIncident activeIncident)
        {
            try
            {
                SupportIncidentRapUp rapUp =
                    SupportIncidentRapUpFactory.CreateWithAfterContext(
                        activeIncident.AfterContext.Incident,
                        new SupportEventContext[0]);

                string fileName =
                    writer.Write(
                        rapUp);

                lock (syncRoot)
                {
                    activeIncident.FileName =
                        fileName;

                    TryQueueFinalizationLocked(
                        activeIncident);
                }
            }
            catch
            {
                RemoveActiveIncident(
                    activeIncident);

                // A diagnostics write failure must not stop
                // mount control or terminate the worker.
            }
        }

        private void TryFinalize(
            ActiveIncident activeIncident,
            bool allowPartialAfterContext)
        {
            try
            {
                string fileName;

                lock (syncRoot)
                {
                    fileName =
                        activeIncident.FileName;
                }

                if (string.IsNullOrWhiteSpace(
                        fileName))
                {
                    return;
                }

                SupportEventContext[] afterIncident =
                    activeIncident.AfterContext.Snapshot();

                if (afterIncident.Length == 0 ||
                    (!allowPartialAfterContext &&
                     afterIncident.Length < 8))
                {
                    return;
                }

                SupportIncidentRapUp rapUp =
                    SupportIncidentRapUpFactory.CreateWithAfterContext(
                        activeIncident.AfterContext.Incident,
                        afterIncident);

                writer.Rewrite(
                    fileName,
                    rapUp);
            }
            catch
            {
                // Finalization failure leaves the initial
                // Incident file intact and must not affect
                // mount control.
            }
            finally
            {
                RemoveActiveIncident(
                    activeIncident);
            }
        }

        private void TryQueueFinalizationLocked(
            ActiveIncident activeIncident)
        {
            if (disposed ||
                activeIncident.FinalizationQueued ||
                string.IsNullOrWhiteSpace(
                    activeIncident.FileName))
            {
                return;
            }

            if (activeIncident.AfterContext.Snapshot().Length < 8)
            {
                return;
            }

            try
            {
                if (finalizationQueue.TryAdd(
                        new PersistenceWorkItem(
                            activeIncident,
                            true)))
                {
                    activeIncident.FinalizationQueued =
                        true;

                    Monitor.Pulse(
                        syncRoot);
                }
            }
            catch (InvalidOperationException)
            {
                // Diagnostics finalization may be dropped
                // during shutdown.
            }
            catch (ObjectDisposedException)
            {
                // Diagnostics finalization may be dropped
                // during shutdown.
            }
        }

        private void TryQueueShutdownFinalizationsLocked()
        {
            for (int index = 0;
                 index < activeIncidents.Count;
                 index++)
            {
                ActiveIncident activeIncident =
                    activeIncidents[index];

                if (activeIncident.FinalizationQueued)
                {
                    continue;
                }

                SupportEventContext[] afterIncident =
                    activeIncident.AfterContext.Snapshot();

                if (afterIncident.Length == 0)
                {
                    continue;
                }

                try
                {
                    if (finalizationQueue.TryAdd(
                            new PersistenceWorkItem(
                                activeIncident,
                                true,
                                true)))
                    {
                        activeIncident.FinalizationQueued =
                            true;
                    }
                }
                catch (InvalidOperationException)
                {
                    // Shutdown finalization is best effort.
                }
                catch (ObjectDisposedException)
                {
                    // Shutdown finalization is best effort.
                }
            }
        }

        private void RemoveActiveIncident(
            ActiveIncident activeIncident)
        {
            lock (syncRoot)
            {
                activeIncidents.Remove(
                    activeIncident);
            }
        }

        private sealed class ActiveIncident
        {
            internal ActiveIncident(
                SupportEventRecord incident)
            {
                AfterContext =
                    new SupportIncidentAfterContext(
                        incident);
            }

            internal SupportIncidentAfterContext AfterContext { get; }

            internal string FileName { get; set; }

            internal bool FinalizationQueued { get; set; }
        }

        private sealed class PersistenceWorkItem
        {
            internal PersistenceWorkItem(
                ActiveIncident activeIncident,
                bool isFinalization)
                : this(
                    activeIncident,
                    isFinalization,
                    false)
            {
            }

            internal PersistenceWorkItem(
                ActiveIncident activeIncident,
                bool isFinalization,
                bool allowPartialAfterContext)
            {
                ActiveIncident =
                    activeIncident;

                IsFinalization =
                    isFinalization;

                AllowPartialAfterContext =
                    allowPartialAfterContext;
            }

            internal ActiveIncident ActiveIncident { get; }

            internal bool IsFinalization { get; }

            internal bool AllowPartialAfterContext { get; }
        }
    }
}