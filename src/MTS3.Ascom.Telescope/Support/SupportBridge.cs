using System;
using System.Diagnostics;

namespace ASCOM.LocalServer.Support
{
    /// <summary>
    /// Process-owned lifecycle boundary for support services.
    /// </summary>
    internal sealed class SupportBridge : IDisposable
    {
        private const string StatusPipeNamePrefix =
            "ASCOM.MtsMTS3Telescope.Center.Status.v1.Session-";

        private readonly NamedPipeStatusTransport statusTransport;

        internal SupportBridge()
        {
            statusTransport =
                TryStartDefaultStatusTransport();
        }

        internal SupportBridge(
            string statusPipeName)
        {
            statusTransport =
                TryStartStatusTransport(
                    statusPipeName);
        }

        public void Dispose()
        {
            if (statusTransport == null)
            {
                return;
            }

            try
            {
                statusTransport.Dispose();
            }
            catch
            {
                // Support cleanup must never interrupt
                // Local Server shutdown.
            }
        }

        private static NamedPipeStatusTransport
            TryStartDefaultStatusTransport()
        {
            try
            {
                return TryStartStatusTransport(
                    CreateDefaultStatusPipeName());
            }
            catch
            {
                // Support startup is fail-closed for IPC,
                // but mount startup must remain fail-open.
                return null;
            }
        }

        private static string
            CreateDefaultStatusPipeName()
        {
            using (Process currentProcess =
                Process.GetCurrentProcess())
            {
                return
                    StatusPipeNamePrefix +
                    currentProcess.SessionId;
            }
        }

        private static NamedPipeStatusTransport
            TryStartStatusTransport(
                string pipeName)
        {
            NamedPipeStatusTransport transport = null;

            try
            {
                transport =
                    new NamedPipeStatusTransport(
                        pipeName);

                transport.Start();

                return transport;
            }
            catch
            {
                if (transport != null)
                {
                    try
                    {
                        transport.Dispose();
                    }
                    catch
                    {
                        // Partial support startup cleanup
                        // is best effort.
                    }
                }

                // Disable only the support endpoint.
                return null;
            }
        }
    }
}
