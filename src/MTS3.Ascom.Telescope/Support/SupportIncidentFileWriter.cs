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

        internal string Write(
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

            return fileName;
        }

        internal void Rewrite(
            string fileName,
            SupportIncidentRapUp rapUp)
        {
            if (string.IsNullOrWhiteSpace(
                    fileName))
            {
                throw new ArgumentException(
                    "Incident file name must not be empty or whitespace.",
                    nameof(fileName));
            }

            if (!string.Equals(
                    Path.GetFileName(
                        fileName),
                    fileName,
                    StringComparison.Ordinal) ||
                !fileName.StartsWith(
                    "MTS3-ASCOM-Incident-",
                    StringComparison.Ordinal) ||
                !fileName.EndsWith(
                    ".json",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    "Incident file name is not an owned Incident file identity.",
                    nameof(fileName));
            }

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

            string filePath =
                Path.Combine(
                    destinationDirectory,
                    fileName);

            if (!File.Exists(
                    filePath))
            {
                throw new FileNotFoundException(
                    "Incident file to rewrite was not found.",
                    filePath);
            }

            string temporaryFilePath =
                filePath +
                ".tmp-" +
                Guid.NewGuid().ToString("N");

            try
            {
                File.WriteAllBytes(
                    temporaryFilePath,
                    payload);

                File.Replace(
                    temporaryFilePath,
                    filePath,
                    null);
            }
            finally
            {
                try
                {
                    if (File.Exists(
                            temporaryFilePath))
                    {
                        File.Delete(
                            temporaryFilePath);
                    }
                }
                catch
                {
                    // Temporary-file cleanup failure must not hide
                    // the primary rewrite result or failure.
                }
            }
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