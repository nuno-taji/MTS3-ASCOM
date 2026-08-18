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
    }
}