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

    internal static class HardwareSupportDiagnosticEvents
    {
        internal static event Action<bool> HardwareConnectionChanged;

        internal static void RaiseHardwareConnectionChanged(
            bool connected)
        {
            Action<bool> handlers =
                HardwareConnectionChanged;

            if (handlers == null)
            {
                return;
            }

            foreach (Action<bool> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(connected);
                }
                catch
                {
                    // Diagnostic notification failure must never escape
                    // into mount operation code.
                }
            }
        }

        internal static event Action<string> GotoStateChanged;

        internal static void RaiseGotoStateChanged(
            string state)
        {
            Action<string> handlers =
                GotoStateChanged;

            if (handlers == null)
            {
                return;
            }

            foreach (Action<string> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(state);
                }
                catch
                {
                    // Diagnostic notification failure must never escape
                    // into mount operation code.
                }
            }
        }

        internal static event Action<string> MoveAxisStateChanged;

        internal static void RaiseMoveAxisStateChanged(
            string state)
        {
            Action<string> handlers =
                MoveAxisStateChanged;

            if (handlers == null)
            {
                return;
            }

            foreach (Action<string> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(state);
                }
                catch
                {
                    // Diagnostic notification failure must never escape
                    // into mount operation code.
                }
            }
        }

        internal static event Action<string, string> IncidentOccurred;

        internal static void RaiseIncidentOccurred(
            string code,
            string detail)
        {
            Action<string, string> handlers =
                IncidentOccurred;

            if (handlers == null)
            {
                return;
            }

            foreach (Action<string, string> handler in
                handlers.GetInvocationList())
            {
                try
                {
                    handler(
                        code,
                        detail);
                }
                catch
                {
                    // Diagnostic notification failure must never escape
                    // into mount operation code.
                }
            }
        }
    }
}
