using System;

namespace ASCOM.LocalServer.Support
{
    internal sealed class SupportEventRecord
    {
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
        }

        internal DateTime CapturedUtc { get; }

        internal string Category { get; }

        internal string Code { get; }

        internal string Detail { get; }

        internal StatusSnapshot StatusAtIncident { get; }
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
                records[nextIndex] = record;
                nextIndex = (nextIndex + 1) % records.Length;

                if (count < records.Length)
                {
                    count++;
                }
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
