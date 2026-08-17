using System;

namespace ASCOM.LocalServer.Support
{
    internal sealed class SupportIncidentRapUp
    {
        private readonly SupportEventContext[] beforeIncident;
        private readonly SupportEventContext[] afterIncident;

        internal SupportIncidentRapUp(
            DateTime capturedUtc,
            string issueCode,
            string detail,
            StatusSnapshot statusAtIncident,
            SupportEventContext[] beforeIncident,
            SupportEventContext[] afterIncident)
        {
            if (string.IsNullOrWhiteSpace(issueCode))
            {
                throw new ArgumentException(
                    "Issue code must not be empty or whitespace.",
                    nameof(issueCode));
            }

            CapturedUtc = capturedUtc;
            IssueCode = issueCode;
            Detail = detail;
            StatusAtIncident = statusAtIncident;

            this.beforeIncident =
                beforeIncident == null
                    ? null
                    : (SupportEventContext[])beforeIncident.Clone();

            this.afterIncident =
                afterIncident == null
                    ? null
                    : (SupportEventContext[])afterIncident.Clone();
        }

        internal DateTime CapturedUtc { get; }

        internal string IssueCode { get; }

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

        internal SupportEventContext[] AfterIncident
        {
            get
            {
                return afterIncident == null
                    ? null
                    : (SupportEventContext[])afterIncident.Clone();
            }
        }
    }
}