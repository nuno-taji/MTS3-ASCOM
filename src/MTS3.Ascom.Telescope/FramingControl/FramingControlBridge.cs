using System;
using ASCOM.LocalServer.Support;
using MTS3.Core.FramingProtocol;

namespace ASCOM.LocalServer.FramingControl
{
    /// <summary>
    /// Owns the active Framing control session boundary between
    /// the ordered Named Pipe transport and future hardware actions.
    /// </summary>
    internal sealed class FramingControlBridge : IDisposable
    {
        private readonly object controlLock =
            new object();

        private readonly FramingSessionGate sessionGate =
            new FramingSessionGate();

        private readonly Func<
            FramingStartWireMessage,
            bool> startFraming;

        private readonly Action stopFraming;
        private readonly Action requestStopProgress;
        private readonly Action requestWatchdogStart;
        private readonly Action requestWatchdogStop;
        private readonly Action<Exception> reportFailure;
        private readonly Func<TimeSpan> getMonotonicElapsed;

        private readonly NamedPipeFramingTransport transport;

        private bool disposed;
        private TimeSpan? heartbeatLeaseElapsed;

        private bool stoppingStopSucceeded;
        private Exception stoppingStopFailure;

        internal FramingControlBridge(
            string pipeName,
            Func<FramingStartWireMessage, bool> startFraming,
            Action stopFraming,
            Action<Exception> reportFailure)
            : this(
                pipeName,
                startFraming,
                stopFraming,
                () => { },
                reportFailure)
        {
        }

        internal FramingControlBridge(
            string pipeName,
            Func<FramingStartWireMessage, bool> startFraming,
            Action stopFraming,
            Action requestStopProgress,
            Action<Exception> reportFailure)
            : this(
                pipeName,
                startFraming,
                stopFraming,
                requestStopProgress,
                reportFailure,
                CreateMonotonicElapsedSource())
        {
        }

        internal FramingControlBridge(
            string pipeName,
            Func<FramingStartWireMessage, bool> startFraming,
            Action stopFraming,
            Action requestStopProgress,
            Action requestWatchdogStart,
            Action requestWatchdogStop,
            Action<Exception> reportFailure)
            : this(
                pipeName,
                startFraming,
                stopFraming,
                requestStopProgress,
                reportFailure,
                CreateMonotonicElapsedSource())
        {
            if (requestWatchdogStart == null)
            {
                throw new ArgumentNullException(
                    nameof(requestWatchdogStart));
            }

            if (requestWatchdogStop == null)
            {
                throw new ArgumentNullException(
                    nameof(requestWatchdogStop));
            }

            this.requestWatchdogStart =
                requestWatchdogStart;

            this.requestWatchdogStop =
                requestWatchdogStop;
        }
        internal FramingControlBridge(
            string pipeName,
            Func<FramingStartWireMessage, bool> startFraming,
            Action stopFraming,
            Action requestStopProgress,
            Action<Exception> reportFailure,
            Func<TimeSpan> getMonotonicElapsed)
        {
            if (startFraming == null)
            {
                throw new ArgumentNullException(
                    nameof(startFraming));
            }

            if (stopFraming == null)
            {
                throw new ArgumentNullException(
                    nameof(stopFraming));
            }

            if (requestStopProgress == null)
            {
                throw new ArgumentNullException(
                    nameof(requestStopProgress));
            }

            if (getMonotonicElapsed == null)
            {
                throw new ArgumentNullException(
                    nameof(getMonotonicElapsed));
            }

            this.startFraming =
                startFraming;

            this.stopFraming =
                stopFraming;

            this.requestStopProgress =
                requestStopProgress;

            this.requestWatchdogStart =
                () => { };

            this.requestWatchdogStop =
                () => { };

            this.reportFailure =
                reportFailure;

            this.getMonotonicElapsed =
                getMonotonicElapsed;

            transport =
                new NamedPipeFramingTransport(
                    pipeName,
                    HandleStart,
                    HandleHeartbeat,
                    HandleStop,
                    HandleClientDisconnected,
                    reportFailure);
        }

        internal void Start()
        {
            lock (controlLock)
            {
                if (disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(FramingControlBridge));
                }

                transport.Start();
            }
        }

        /// <summary>
        /// Retires the Framing session after the hardware-owned retained
        /// final-disconnect safety STOP and teardown have completed.
        ///
        /// This method performs no hardware STOP and starts no physical-stop
        /// progression. It only removes the obsolete Bridge session.
        /// </summary>
        /// <summary>
        /// Resolves retained final-disconnect hardware safety and retires
        /// the obsolete Framing session under one Bridge serialization
        /// boundary.
        ///
        /// Holding controlLock across the hardware resolver prevents an
        /// ordinary pipe STOP from entering HandleStop between hardware
        /// teardown and Bridge session retirement.
        /// </summary>
        internal bool TryResolveRetainedFinalDisconnect(
            Func<bool> resolveRetainedFinalDisconnectSafetyStop)
        {
            if (resolveRetainedFinalDisconnectSafetyStop == null)
            {
                throw new ArgumentNullException(
                    nameof(resolveRetainedFinalDisconnectSafetyStop));
            }

            lock (controlLock)
            {
                if (disposed)
                {
                    return false;
                }

                if (!resolveRetainedFinalDisconnectSafetyStop())
                {
                    return false;
                }

                // Monitor locks are re-entrant on the owning thread.
                // Keep controlLock held while the existing completion
                // routine retires the Bridge session.
                return TryCompleteRetainedFinalDisconnect();
            }
        }
        internal bool TryCompleteRetainedFinalDisconnect()
        {
            lock (controlLock)
            {
                if (disposed)
                {
                    return false;
                }

                if (sessionGate.State ==
                    FramingSessionState.Idle)
                {
                    heartbeatLeaseElapsed =
                        null;

                    ResetStoppingOutcome();

                    return true;
                }

                string sessionId =
                    sessionGate.CurrentSessionId;

                if (sessionId == null)
                {
                    return false;
                }

                if (sessionGate.State ==
                    FramingSessionState.Active)
                {
                    if (!sessionGate.TryBeginStopping(
                            sessionId))
                    {
                        return false;
                    }
                }

                if (sessionGate.State !=
                    FramingSessionState.Stopping)
                {
                    return false;
                }

                bool completed =
                    sessionGate.TryCompleteStop(
                        sessionId);

                if (completed)
                {
                    heartbeatLeaseElapsed =
                        null;

                    ResetStoppingOutcome();
                }

                return completed;
            }
        }
        internal bool TryCompleteStop(
            string sessionId)
        {
            lock (controlLock)
            {
                if (disposed)
                {
                    return false;
                }

                bool completed =
                    sessionGate.TryCompleteStop(
                        sessionId);

                if (completed)
                {
                    ResetStoppingOutcome();
                }

                return completed;
            }
        }

        /// <summary>
        /// Performs one synchronous physical-stop progression attempt.
        ///
        /// The hardware callback is deliberately invoked without holding
        /// controlLock. If physical stop is confirmed, only the same
        /// captured Framing session may transition from Stopping to Idle.
        /// </summary>
        internal bool TryProgressStop(
            Func<bool> progressFramingStop)
        {
            if (progressFramingStop == null)
            {
                throw new ArgumentNullException(
                    nameof(progressFramingStop));
            }

            string sessionId;

            lock (controlLock)
            {
                if (disposed ||
                    sessionGate.State !=
                        FramingSessionState.Stopping ||
                    !stoppingStopSucceeded ||
                    stoppingStopFailure != null)
                {
                    return false;
                }

                sessionId =
                    sessionGate.CurrentSessionId;

                if (sessionId == null)
                {
                    return false;
                }
            }

            bool physicalStopConfirmed =
                progressFramingStop();

            if (!physicalStopConfirmed)
            {
                return false;
            }

            lock (controlLock)
            {
                if (disposed ||
                    sessionGate.State !=
                        FramingSessionState.Stopping ||
                    !string.Equals(
                        sessionGate.CurrentSessionId,
                        sessionId,
                        StringComparison.Ordinal))
                {
                    return false;
                }

                bool completed =
                    sessionGate.TryCompleteStop(
                        sessionId);

                if (completed)
                {
                    ResetStoppingOutcome();
                }

                return completed;
            }
        }

        internal bool TryHandleHeartbeatTimeout(
            TimeSpan timeout)
        {
            lock (controlLock)
            {
                if (disposed ||
                    sessionGate.State !=
                        FramingSessionState.Active)
                {
                    return false;
                }

                if (!heartbeatLeaseElapsed.HasValue)
                {
                    throw new InvalidOperationException(
                        "Active Framing session has no Heartbeat " +
                        "lease baseline.");
                }

                TimeSpan now =
                    getMonotonicElapsed();

                if (now - heartbeatLeaseElapsed.Value <
                    timeout)
                {
                    return false;
                }

                string sessionId =
                    sessionGate.CurrentSessionId;

                if (sessionId == null ||
                    !sessionGate.TryBeginStopping(
                        sessionId))
                {
                    throw new InvalidOperationException(
                        "Expired Framing Heartbeat lease could not " +
                        "transition the active session to Stopping.");
                }

                ResetStoppingOutcome();

                try
                {
                    stopFraming();

                    stoppingStopSucceeded =
                        true;

                    RequestWatchdogStopSafely();

                    RequestStopProgressSafely();

                    return true;
                }
                catch (Exception ex)
                {
                    stoppingStopFailure =
                        ex;

                    throw;
                }
            }
        }
        internal bool TryRetryFailedStop()
        {
            lock (controlLock)
            {
                if (disposed ||
                    sessionGate.State !=
                        FramingSessionState.Stopping ||
                    stoppingStopSucceeded ||
                    stoppingStopFailure == null)
                {
                    return false;
                }

                try
                {
                    stopFraming();

                    stoppingStopFailure =
                        null;

                    stoppingStopSucceeded =
                        true;

                    RequestWatchdogStopSafely();

                    RequestStopProgressSafely();

                    return true;
                }
                catch (Exception ex)
                {
                    stoppingStopFailure =
                        ex;

                    throw;
                }
            }
        }
        public void Dispose()
        {
            lock (controlLock)
            {
                if (disposed)
                {
                    return;
                }

                disposed =
                    true;

                if (sessionGate.State ==
                    FramingSessionState.Active)
                {
                    string sessionId =
                        sessionGate.CurrentSessionId;

                    if (sessionId != null &&
                        sessionGate.TryBeginStopping(
                            sessionId))
                    {
                        ResetStoppingOutcome();

                        try
                        {
                            stopFraming();

                            stoppingStopSucceeded =
                                true;
                        }
                        catch (Exception ex)
                        {
                            stoppingStopFailure =
                                ex;

                            ReportFailureSafely(
                                ex);
                        }
                    }
                }

                transport.Dispose();
            }
        }

        private FramingStartResultWireMessage
            HandleStart(
                FramingStartWireMessage message)
        {
            lock (controlLock)
            {
                if (disposed ||
                    sessionGate.State !=
                        FramingSessionState.Idle)
                {
                    return CreateStartResult(
                        message,
                        false);
                }

                try
                {
                    bool started =
                        startFraming(
                            message);

                    if (!started)
                    {
                        return CreateStartResult(
                            message,
                            false);
                    }

                    TimeSpan leaseElapsed =
                        getMonotonicElapsed();

                    requestWatchdogStart();

                    if (!sessionGate.TryActivate(
                            message.FramingSessionId))
                    {
                        throw new InvalidOperationException(
                            "Framing motion started, but the session " +
                            "could not transition from Idle to Active.");
                    }

                    heartbeatLeaseElapsed =
                        leaseElapsed;

                    return CreateStartResult(
                        message,
                        true);
                }
                catch
                {
                    BeginUncertainStartStopping(
                        message.FramingSessionId);

                    throw;
                }
            }
        }

        private void HandleHeartbeat(
            FramingHeartbeatWireMessage message)
        {
            lock (controlLock)
            {
                if (disposed)
                {
                    return;
                }

                if (sessionGate.AcceptHeartbeat(
                        message.FramingSessionId))
                {
                    heartbeatLeaseElapsed =
                        getMonotonicElapsed();
                }
            }
        }

        private FramingStopResultWireMessage
            HandleStop(
                FramingStopWireMessage message)
        {
            lock (controlLock)
            {
                if (disposed)
                {
                    return CreateStopResult(
                        message,
                        false);
                }

                string currentSessionId =
                    sessionGate.CurrentSessionId;

                if (!string.Equals(
                        currentSessionId,
                        message.FramingSessionId,
                        StringComparison.Ordinal))
                {
                    return CreateStopResult(
                        message,
                        false);
                }

                if (sessionGate.State ==
                    FramingSessionState.Stopping)
                {
                    if (stoppingStopFailure != null)
                    {
                        throw stoppingStopFailure;
                    }

                    if (!stoppingStopSucceeded)
                    {
                        throw new InvalidOperationException(
                            "Framing session is Stopping, but no " +
                            "successful safety-stop request is recorded.");
                    }

                    return CreateStopResult(
                        message,
                        true);
                }

                if (sessionGate.State !=
                    FramingSessionState.Active)
                {
                    return CreateStopResult(
                        message,
                        false);
                }

                if (!sessionGate.TryBeginStopping(
                        message.FramingSessionId))
                {
                    return CreateStopResult(
                        message,
                        false);
                }

                ResetStoppingOutcome();

                try
                {
                    stopFraming();

                    stoppingStopSucceeded =
                        true;

                    RequestWatchdogStopSafely();

                    RequestStopProgressSafely();
                }
                catch (Exception ex)
                {
                    stoppingStopFailure =
                        ex;

                    throw;
                }

                return CreateStopResult(
                    message,
                    true);
            }
        }

        private void HandleClientDisconnected()
        {
            lock (controlLock)
            {
                if (disposed)
                {
                    return;
                }

                if (sessionGate.State ==
                    FramingSessionState.Idle)
                {
                    return;
                }

                if (sessionGate.State ==
                    FramingSessionState.Stopping)
                {
                    if (stoppingStopFailure != null)
                    {
                        throw stoppingStopFailure;
                    }

                    if (!stoppingStopSucceeded)
                    {
                        throw new InvalidOperationException(
                            "Framing client disconnected while the " +
                            "session was Stopping without a confirmed " +
                            "safety-stop request.");
                    }

                    return;
                }

                string sessionId =
                    sessionGate.CurrentSessionId;

                if (sessionId == null ||
                    !sessionGate.TryBeginStopping(
                        sessionId))
                {
                    throw new InvalidOperationException(
                        "Active Framing session could not enter Stopping " +
                        "during client disconnect.");
                }

                ResetStoppingOutcome();

                try
                {
                    stopFraming();

                    stoppingStopSucceeded =
                        true;

                    RequestWatchdogStopSafely();

                    RequestStopProgressSafely();
                }
                catch (Exception ex)
                {
                    stoppingStopFailure =
                        ex;

                    throw;
                }
            }
        }

        private void BeginUncertainStartStopping(
            string sessionId)
        {
            sessionGate.TryBeginStoppingForUncertainStart(
                sessionId);

            ResetStoppingOutcome();

            try
            {
                stopFraming();

                stoppingStopSucceeded =
                    true;

                RequestWatchdogStopSafely();

                RequestStopProgressSafely();
            }
            catch (Exception ex)
            {
                stoppingStopFailure =
                    ex;

                RequestWatchdogStartSafely();

                // Preserve the original Start exception as the
                // connection-origin failure, but retain this safety
                // failure so disconnect handling fails closed.
                ReportFailureSafely(
                    ex);
            }
        }

        private void RequestWatchdogStartSafely()
        {
            try
            {
                requestWatchdogStart();
            }
            catch (Exception ex)
            {
                // The hardware STOP is still unresolved. Preserve the
                // unresolved state even if watchdog arming cannot be posted.
                ReportFailureSafely(
                    ex);
            }
        }
        private void RequestWatchdogStopSafely()
        {
            try
            {
                requestWatchdogStop();
            }
            catch (Exception ex)
            {
                // Hardware STOP has already succeeded.
                // Timer-stop failure must not undo that safety result.
                ReportFailureSafely(
                    ex);
            }
        }

        private void RequestStopProgressSafely()
        {
            try
            {
                requestStopProgress();
            }
            catch (Exception ex)
            {
                // A successful hardware safety-stop remains successful.
                // Progression arming failure is diagnostic and fail-closed:
                // the Framing session remains Stopping.
                ReportFailureSafely(
                    ex);
            }
        }

        private static Func<TimeSpan>
            CreateMonotonicElapsedSource()
        {
            System.Diagnostics.Stopwatch stopwatch =
                System.Diagnostics.Stopwatch.StartNew();

            return
                () => stopwatch.Elapsed;
        }
        private void ResetStoppingOutcome()
        {
            stoppingStopSucceeded =
                false;

            stoppingStopFailure =
                null;
        }

        private void ReportFailureSafely(
            Exception exception)
        {
            if (reportFailure == null)
            {
                return;
            }

            try
            {
                reportFailure(
                    exception);
            }
            catch
            {
                // Diagnostic reporting must never replace the
                // safety-control result.
            }
        }

        private static FramingStartResultWireMessage
            CreateStartResult(
                FramingStartWireMessage message,
                bool accepted)
        {
            return
                new FramingStartResultWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.StartResultKind,
                    message.FramingSessionId,
                    accepted);
        }

        private static FramingStopResultWireMessage
            CreateStopResult(
                FramingStopWireMessage message,
                bool accepted)
        {
            return
                new FramingStopResultWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.StopResultKind,
                    message.FramingSessionId,
                    accepted);
        }
    }
}
