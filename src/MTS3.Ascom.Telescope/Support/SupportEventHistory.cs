using System;

namespace ASCOM.LocalServer.Support
{
    internal sealed class SupportEventContext
    {
        internal SupportEventContext(
            DateTime capturedUtc,
            string category,
            string code,
            string detail)
        {
            CapturedUtc = capturedUtc;
            Category = category;
            Code = code;
            Detail = detail;
        }

        internal DateTime CapturedUtc { get; }

        internal string Category { get; }

        internal string Code { get; }

        internal string Detail { get; }
    }

    internal sealed class SupportEventRecord
    {
        private readonly SupportEventContext[] beforeIncident;
        internal SupportEventRecord(
            DateTime capturedUtc,
            string category,
            string code,
            string detail = null)
            : this(
                capturedUtc,
                category,
                code,
                detail,
                null)
        {
        }

        internal SupportEventRecord(
            DateTime capturedUtc,
            string category,
            string code,
            string detail,
            StatusSnapshot statusAtIncident)
            : this(
                capturedUtc,
                category,
                code,
                detail,
                statusAtIncident,
                null)
        {
        }

        internal SupportEventRecord(
            DateTime capturedUtc,
            string category,
            string code,
            string detail,
            StatusSnapshot statusAtIncident,
            SupportEventContext[] beforeIncident)
        {
            if (string.IsNullOrWhiteSpace(category))
            {
                throw new ArgumentException(
                    "Category must not be empty or whitespace.",
                    nameof(category));
            }

            if (string.IsNullOrWhiteSpace(code))
            {
                throw new ArgumentException(
                    "Code must not be empty or whitespace.",
                    nameof(code));
            }

            CapturedUtc = capturedUtc;
            Category = category;
            Code = code;
            Detail = detail;
            StatusAtIncident = statusAtIncident;
            this.beforeIncident =
                beforeIncident == null
                    ? null
                    : (SupportEventContext[])beforeIncident.Clone();
        }

        internal DateTime CapturedUtc { get; }

        internal string Category { get; }

        internal string Code { get; }

        internal string Detail { get; }

        internal StatusSnapshot StatusAtIncident { get; }

        internal SupportEventContext[] BeforeIncident
        {
            get
            {
                return beforeIncident == null
                    ? null
                    : (SupportEventContext[])beforeIncident.Clone();
            }
        }
    }

    internal sealed class SupportEventHistory
    {
        private readonly object syncRoot = new object();
        private readonly SupportEventRecord[] records;

        private int nextIndex;
        private int count;

        internal SupportEventHistory(int capacity)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(capacity),
                    "Capacity must be greater than zero.");
            }

            records = new SupportEventRecord[capacity];
        }

        internal void Add(SupportEventRecord record)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            lock (syncRoot)
            {
                AddCore(record);
            }
        }

        internal SupportEventRecord AddIncident(
            DateTime capturedUtc,
            string code,
            string detail,
            StatusSnapshot statusAtIncident)
        {
            lock (syncRoot)
            {
                SupportEventContext[] beforeIncident = null;

                try
                {
                    beforeIncident = CaptureContextCore();
                }
                catch
                {
                    // Before-Incident capture failure must not
                    // suppress the Incident itself.
                }

                SupportEventRecord incident =
                    new SupportEventRecord(
                        capturedUtc,
                        "Incident",
                        code,
                        detail,
                        statusAtIncident,
                        beforeIncident);

                AddCore(
                    incident);

                return incident;
            }
        }

        private SupportEventContext[] CaptureContextCore()
        {
            var snapshot = new SupportEventContext[count];
            int oldestIndex =
                count == records.Length ? nextIndex : 0;

            for (int index = 0; index < count; index++)
            {
                SupportEventRecord record =
                    records[(oldestIndex + index) % records.Length];

                snapshot[index] =
                    new SupportEventContext(
                        record.CapturedUtc,
                        record.Category,
                        record.Code,
                        record.Detail);
            }

            return snapshot;
        }

        private void AddCore(SupportEventRecord record)
        {
            records[nextIndex] = record;
            nextIndex = (nextIndex + 1) % records.Length;

            if (count < records.Length)
            {
                count++;
            }
        }

        internal SupportEventContext[] SnapshotAfterIncident(
            SupportEventRecord incident)
        {
            if (incident == null)
            {
                throw new ArgumentNullException(nameof(incident));
            }

            lock (syncRoot)
            {
                int oldestIndex =
                    count == records.Length ? nextIndex : 0;

                int incidentIndex = -1;

                for (int index = 0; index < count; index++)
                {
                    SupportEventRecord record =
                        records[(oldestIndex + index) % records.Length];

                    if (ReferenceEquals(record, incident))
                    {
                        incidentIndex = index;
                        break;
                    }
                }

                if (incidentIndex < 0)
                {
                    return null;
                }

                int afterCount =
                    count - incidentIndex - 1;

                var snapshot =
                    new SupportEventContext[afterCount];

                for (int index = 0; index < afterCount; index++)
                {
                    SupportEventRecord record =
                        records[
                            (oldestIndex +
                             incidentIndex +
                             index +
                             1) % records.Length];

                    snapshot[index] =
                        new SupportEventContext(
                            record.CapturedUtc,
                            record.Category,
                            record.Code,
                            record.Detail);
                }

                return snapshot;
            }
        }

        internal SupportEventRecord[] Snapshot()
        {
            lock (syncRoot)
            {
                var snapshot = new SupportEventRecord[count];
                int oldestIndex =
                    count == records.Length ? nextIndex : 0;

                for (int index = 0; index < count; index++)
                {
                    snapshot[index] =
                        records[(oldestIndex + index) % records.Length];
                }

                return snapshot;
            }
        }
    }
}
