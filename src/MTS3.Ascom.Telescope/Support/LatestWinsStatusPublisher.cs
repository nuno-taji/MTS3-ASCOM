using System;
using System.Threading.Tasks;

namespace ASCOM.LocalServer.Support
{
    internal sealed class LatestWinsStatusPublisher : IDisposable
    {
        private readonly object syncRoot = new object();
        private readonly Func<StatusSnapshot, Task> deliverAsync;
        private readonly Action<Exception> reportFailure;

        private StatusSnapshot pendingSnapshot;
        private bool drainActive;
        private bool disposed;

        internal LatestWinsStatusPublisher(
            Func<StatusSnapshot, Task> deliverAsync,
            Action<Exception> reportFailure = null)
        {
            this.deliverAsync =
                deliverAsync ??
                throw new ArgumentNullException(nameof(deliverAsync));

            this.reportFailure = reportFailure;
        }

        internal bool Publish(StatusSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            lock (syncRoot)
            {
                if (disposed)
                {
                    return false;
                }

                if (drainActive)
                {
                    pendingSnapshot = snapshot;
                    return true;
                }

                drainActive = true;
            }

            _ = Task.Run(() => DrainAsync(snapshot));
            return true;
        }

        public void Dispose()
        {
            lock (syncRoot)
            {
                disposed = true;
                pendingSnapshot = null;
            }
        }

        private async Task DrainAsync(StatusSnapshot currentSnapshot)
        {
            while (true)
            {
                try
                {
                    Task delivery = deliverAsync(currentSnapshot);
                    await delivery.ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    ReportFailure(ex);
                }

                lock (syncRoot)
                {
                    if (disposed || pendingSnapshot == null)
                    {
                        pendingSnapshot = null;
                        drainActive = false;
                        return;
                    }

                    currentSnapshot = pendingSnapshot;
                    pendingSnapshot = null;
                }
            }
        }

        private void ReportFailure(Exception exception)
        {
            if (reportFailure == null)
            {
                return;
            }

            try
            {
                reportFailure(exception);
            }
            catch
            {
                // Failure reporting must never interrupt status delivery.
            }
        }
    }
}
