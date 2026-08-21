using System;

namespace ASCOM.LocalServer.Support
{
    internal sealed class SupportIncidentAfterContext
    {
        private const int MaximumAfterEventCount = 8;

        private readonly object syncRoot =
            new object();

        private readonly SupportEventContext[] afterIncident =
            new SupportEventContext[MaximumAfterEventCount];

        private int count;

        internal SupportIncidentAfterContext(
            SupportEventRecord incident)
        {
            if (incident == null)
            {
                throw new ArgumentNullException(
                    nameof(incident));
            }

            Incident =
                incident;
        }

        internal SupportEventRecord Incident { get; }

        internal bool TryAdd(
            SupportEventRecord record)
        {
            if (record == null)
            {
                throw new ArgumentNullException(
                    nameof(record));
            }

            lock (syncRoot)
            {
                if (count >= afterIncident.Length)
                {
                    return false;
                }

                afterIncident[count] =
                    new SupportEventContext(
                        record.CapturedUtc,
                        record.Category,
                        record.Code,
                        record.Detail);

                count++;

                return true;
            }
        }

        internal SupportEventContext[] Snapshot()
        {
            lock (syncRoot)
            {
                var snapshot =
                    new SupportEventContext[count];

                Array.Copy(
                    afterIncident,
                    snapshot,
                    count);

                return snapshot;
            }
        }
    }
}