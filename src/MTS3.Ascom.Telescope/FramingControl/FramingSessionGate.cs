using System;

namespace ASCOM.LocalServer.FramingControl
{
    internal enum FramingSessionState
    {
        Idle,
        Active,
        Stopping
    }

    /// <summary>
    /// Owns only Framing session identity and lifecycle state.
    /// It does not perform hardware or transport operations.
    /// </summary>
    internal sealed class FramingSessionGate
    {
        private readonly object syncRoot =
            new object();

        private FramingSessionState state =
            FramingSessionState.Idle;

        private string currentSessionId;

        internal FramingSessionState State
        {
            get
            {
                lock (syncRoot)
                {
                    return state;
                }
            }
        }

        internal string CurrentSessionId
        {
            get
            {
                lock (syncRoot)
                {
                    return currentSessionId;
                }
            }
        }

        internal bool TryActivate(
            string sessionId)
        {
            if (sessionId == null)
            {
                throw new ArgumentNullException(
                    nameof(sessionId));
            }

            lock (syncRoot)
            {
                if (state != FramingSessionState.Idle)
                {
                    return false;
                }

                currentSessionId =
                    sessionId;

                state =
                    FramingSessionState.Active;

                return true;
            }
        }

        internal bool AcceptHeartbeat(
            string sessionId)
        {
            if (sessionId == null)
            {
                throw new ArgumentNullException(
                    nameof(sessionId));
            }

            lock (syncRoot)
            {
                return
                    state == FramingSessionState.Active &&
                    string.Equals(
                        currentSessionId,
                        sessionId,
                        StringComparison.Ordinal);
            }
        }

        internal bool TryBeginStopping(
            string sessionId)
        {
            if (sessionId == null)
            {
                throw new ArgumentNullException(
                    nameof(sessionId));
            }

            lock (syncRoot)
            {
                if (!string.Equals(
                        currentSessionId,
                        sessionId,
                        StringComparison.Ordinal))
                {
                    return false;
                }

                if (state == FramingSessionState.Active)
                {
                    state =
                        FramingSessionState.Stopping;

                    return true;
                }

                if (state == FramingSessionState.Stopping)
                {
                    return true;
                }

                return false;
            }
        }

        internal bool TryBeginStoppingForUncertainStart(
            string sessionId)
        {
            if (sessionId == null)
            {
                throw new ArgumentNullException(
                    nameof(sessionId));
            }

            lock (syncRoot)
            {
                if (state != FramingSessionState.Idle)
                {
                    return false;
                }

                currentSessionId =
                    sessionId;

                state =
                    FramingSessionState.Stopping;

                return true;
            }
        }
        internal bool TryCompleteStop(
            string sessionId)
        {
            if (sessionId == null)
            {
                throw new ArgumentNullException(
                    nameof(sessionId));
            }

            lock (syncRoot)
            {
                if (state != FramingSessionState.Stopping ||
                    !string.Equals(
                        currentSessionId,
                        sessionId,
                        StringComparison.Ordinal))
                {
                    return false;
                }

                currentSessionId =
                    null;

                state =
                    FramingSessionState.Idle;

                return true;
            }
        }
    }
}
