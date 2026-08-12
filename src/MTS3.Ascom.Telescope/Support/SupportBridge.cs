using System;

namespace ASCOM.LocalServer.Support
{
    /// <summary>
    /// Process-owned lifecycle boundary for future support services.
    /// </summary>
    internal sealed class SupportBridge : IDisposable
    {
        public void Dispose()
        {
            // Intentionally inert in Step 1-A.
        }
    }
}
