using System;

namespace ASCOM.LocalServer.Support
{
    internal static class SupportIncidentRapUpFactory
    {
        internal static SupportIncidentRapUp Create(
            SupportEventHistory history,
            SupportEventRecord incident)
        {
            if (history == null)
            {
                throw new ArgumentNullException(nameof(history));
            }

            if (incident == null)
            {
                throw new ArgumentNullException(nameof(incident));
            }

            if (!string.Equals(
                    incident.Category,
                    "Incident",
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Record must be an Incident.",
                    nameof(incident));
            }

            SupportEventContext[] afterIncident =
                history.SnapshotAfterIncident(incident);

            return new SupportIncidentRapUp(
                incident.CapturedUtc,
                incident.Code,
                incident.Detail,
                incident.StatusAtIncident,
                incident.BeforeIncident,
                afterIncident);
        }

        internal static SupportIncidentRapUp CreateWithAfterContext(
            SupportEventRecord incident,
            SupportEventContext[] afterIncident)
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
                throw new ArgumentException(
                    "Record must be an Incident.",
                    nameof(incident));
            }

            return new SupportIncidentRapUp(
                incident.CapturedUtc,
                incident.Code,
                incident.Detail,
                incident.StatusAtIncident,
                incident.BeforeIncident,
                afterIncident);
        }

        internal static SupportIncidentRapUp[] CreateAll(
            SupportEventHistory history)
        {
            if (history == null)
            {
                throw new ArgumentNullException(nameof(history));
            }

            SupportEventRecord[] records =
                history.Snapshot();

            int incidentCount = 0;

            for (int index = 0; index < records.Length; index++)
            {
                if (string.Equals(
                        records[index].Category,
                        "Incident",
                        StringComparison.Ordinal))
                {
                    incidentCount++;
                }
            }

            var rapUps =
                new SupportIncidentRapUp[incidentCount];

            int rapUpIndex = 0;

            for (int recordIndex = 0;
                 recordIndex < records.Length;
                 recordIndex++)
            {
                SupportEventRecord incident =
                    records[recordIndex];

                if (!string.Equals(
                        incident.Category,
                        "Incident",
                        StringComparison.Ordinal))
                {
                    continue;
                }

                int afterCount =
                    records.Length - recordIndex - 1;

                var afterIncident =
                    new SupportEventContext[afterCount];

                for (int afterIndex = 0;
                     afterIndex < afterCount;
                     afterIndex++)
                {
                    SupportEventRecord record =
                        records[recordIndex + afterIndex + 1];

                    afterIncident[afterIndex] =
                        CreateContext(record);
                }

                rapUps[rapUpIndex] =
                    new SupportIncidentRapUp(
                        incident.CapturedUtc,
                        incident.Code,
                        incident.Detail,
                        incident.StatusAtIncident,
                        incident.BeforeIncident,
                        afterIncident);

                rapUpIndex++;
            }

            return rapUps;
        }

        private static SupportEventContext CreateContext(
            SupportEventRecord record)
        {
            return new SupportEventContext(
                record.CapturedUtc,
                record.Category,
                record.Code,
                record.Detail);
        }
    }
}