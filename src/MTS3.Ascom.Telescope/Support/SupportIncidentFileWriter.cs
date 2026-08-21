using System;
using System.Globalization;
using System.IO;
using SharedRapUpWireCodec =
    MTS3.Core.RapUpProtocol.RapUpWireCodec;
using SharedRapUpSnapshotResponseWireMessage =
    MTS3.Core.RapUpProtocol.RapUpSnapshotResponseWireMessage;

namespace ASCOM.LocalServer.Support
{
    internal sealed class SupportIncidentFileWriter
    {
        private const int DefaultRetentionFileCount = 32;

        private const string IncidentFileSearchPattern =
            "MTS3-ASCOM-Incident-*.json";

        private readonly string destinationDirectory;

        internal static string GetDefaultDestinationDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "MTS3-ASCOM",
                "Incidents");
        }

        internal SupportIncidentFileWriter(
            string destinationDirectory)
        {
            if (string.IsNullOrWhiteSpace(
                    destinationDirectory))
            {
                throw new ArgumentException(
                    "Destination directory must not be empty or whitespace.",
                    nameof(destinationDirectory));
            }

            this.destinationDirectory =
                destinationDirectory;
        }

        internal void Write(
            SupportIncidentRapUp rapUp)
        {
            if (rapUp == null)
            {
                throw new ArgumentNullException(
                    nameof(rapUp));
            }

            SharedRapUpSnapshotResponseWireMessage response =
                RapUpWireProducerAdapter.CreateSnapshotResponse(
                    new[]
                    {
                        rapUp
                    });

            byte[] payload =
                SharedRapUpWireCodec.SerializeSnapshotResponse(
                    response);

            Directory.CreateDirectory(
                destinationDirectory);

            string fileName =
                "MTS3-ASCOM-Incident-" +
                rapUp.CapturedUtc
                    .ToUniversalTime()
                    .ToString(
                        "yyyyMMddTHHmmss.fffffffZ",
                        CultureInfo.InvariantCulture) +
                "-" +
                Guid.NewGuid().ToString("N") +
                ".json";

            string filePath =
                Path.Combine(
                    destinationDirectory,
                    fileName);

            File.WriteAllBytes(
                filePath,
                payload);

            ApplyDefaultRetention();
        }

        private void ApplyDefaultRetention()
        {
            string[] files =
                Directory.GetFiles(
                    destinationDirectory,
                    IncidentFileSearchPattern,
                    SearchOption.TopDirectoryOnly);

            if (files.Length <= DefaultRetentionFileCount)
            {
                return;
            }

            Array.Sort(
                files,
                StringComparer.Ordinal);

            int deleteCount =
                files.Length - DefaultRetentionFileCount;

            for (int index = 0;
                 index < deleteCount;
                 index++)
            {
                File.Delete(
                    files[index]);
            }
        }
    }
}