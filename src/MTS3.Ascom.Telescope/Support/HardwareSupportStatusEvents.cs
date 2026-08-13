using System;

namespace ASCOM.LocalServer.Support
{
    internal static class HardwareSupportStatusEvents
    {
        internal static event Action StatusChanged;

        internal static void Raise()
        {
            Action handlers = StatusChanged;

            if (handlers == null)
            {
                return;
            }

            foreach (Action handler in handlers.GetInvocationList())
            {
                try
                {
                    handler();
                }
                catch
                {
                    // Support notification failure must never escape
                    // into mount operation code.
                }
            }
        }
    }
}
