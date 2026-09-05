//
// ASCOM Telescope hardware class for MtsMTS3Telescope
//
// Description:       Shared hardware implementation for the MTS-3 ASCOM telescope driver
//
// Implements:        ASCOM Telescope interface version 4


using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using ASCOM;
using ASCOM.Astrometry;
using ASCOM.Astrometry.AstroUtils;
using ASCOM.Astrometry.NOVAS;
using ASCOM.DeviceInterface;
using ASCOM.LocalServer.Support;
using ASCOM.Utilities;
using MTS3.Core.Communication;
using MTS3.Core.FramingProtocol;
using MTS3.Core.Protocol;
using MTS3.Core.Safety;

namespace ASCOM.MtsMTS3Telescope.Telescope
{
    //
    //
    //
    //

    /// <summary>
    /// ASCOM Telescope hardware class for MtsMTS3Telescope.
    /// </summary>
    [HardwareClass()] // Class attribute flag this as a device hardware class that needs to be disposed by the local server when it exits.
    internal static class TelescopeHardware
    {
        // Constants used for Profile persistence
        internal const string comPortProfileName = "COM Port";
        internal const string comPortDefault = "COM1";

        internal const string loggingLevelProfileName = "Logging Level";
        internal const string loggingLevelDefault = "Off";

        internal const string siteLatitudeProfileName = "Site Latitude";
        internal const string siteLatitudeDefault = "";

        internal const string siteLongitudeProfileName = "Site Longitude";
        internal const string siteLongitudeDefault = "";

        internal const string siteElevationProfileName = "Site Elevation";
        internal const string siteElevationDefault = "";

        // Initial driver-side thresholds for detecting coordinate movement
        // while monitoring an equatorial GOTO. These values do not limit
        // the MTS-3 motor resolution, pointing accuracy or target coordinate
        // resolution. They will be reviewed after the monitoring algorithm
        // has been verified with the actual MTS-3 coordinate responses.
        private const double slewRightAscensionResolutionArcseconds =
            60.0;

        private const double slewDeclinationResolutionArcseconds =
            60.0;

        // GOTO completion tolerances selected from synchronized
        // MTS-3 hardware tests. Right ascension is measured
        // in seconds of time, while Declination is measured in arcseconds.
        private const double slewCompletionRightAscensionToleranceSecondsOfTime =
            2.0;

        private const double slewCompletionDeclinationToleranceArcseconds =
            30.0;

        private static readonly TimeSpan slewStartTimeout =
            TimeSpan.FromSeconds(10.0);

        private static readonly TimeSpan slewSettleTime =
            TimeSpan.FromSeconds(2.0);

        private static readonly TimeSpan slewTargetMismatchTimeout =
            TimeSpan.FromSeconds(30.0);

        private static readonly TimeSpan slewStoppingTimeout =
            TimeSpan.FromSeconds(30.0);

        private static readonly TimeSpan synchronousSlewPollingInterval =
            TimeSpan.FromMilliseconds(500.0);

        private const bool equatorialSlewEnabled = true;

        private const bool equatorialSyncEnabled = true;

        private static string DriverProgId = ""; // ASCOM DeviceID (COM ProgID) for this driver, the value is set by the driver's class initialiser.
        private static string DriverDescription = ""; // The value is set by the driver's class initialiser.

        internal static string comPort; // COM port name (if required)

        private static double? siteLatitude;
        private static double? siteLongitude;
        private static double? siteElevation;

        private static bool connectedState; // Local server's connected state
        private static bool runOnce = false; // Flag to enable "one-off" activities only to run once.

        internal static Util utilities; // ASCOM Utilities object for use as required
        internal static AstroUtils astroUtilities; // ASCOM AstroUtilities object for use as required
        internal static TraceLogger tl; // Local server's trace logger object for diagnostic log with information that you specify
        private static MTS3.Core.LoggingProtocol.LoggingLevel loggingLevel =
            MTS3.Core.LoggingProtocol.LoggingLevel.Off;

        internal static MTS3.Core.LoggingProtocol.LoggingLevel CurrentLoggingLevel =>
            loggingLevel;

        private static List<Guid> uniqueIds = new List<Guid>(); // List of driver instance unique IDs

        private static readonly object connectionLock = new object();
        private static readonly object siteLock = new object();

        private static SerialTransport transport;
        private static Lx200Protocol protocol;

        private static SerialTransport
            responseStreamSynchronizationSubscriptionSource;

        private static Action<bool>
            responseStreamSynchronizationChangedHandler;

        /// <summary>
        /// Driver-side state used to determine whether an equatorial GOTO
        /// is starting, moving, settling or idle.
        /// </summary>
        private enum SlewTrackingState
        {
            Idle,
            Starting,
            Moving,
            Settling,
            Stopping
        }

        private static SlewTrackingState slewTrackingState =
            SlewTrackingState.Idle;

        private static bool hasPreviousSlewCoordinates;

        private static double previousSlewRightAscension;
        private static double previousSlewDeclination;

        private static double slewTargetRightAscension;
        private static double slewTargetDeclination;

        private static DateTime slewStartedUtc =
            DateTime.MinValue;

        private static DateTime lastSlewMotionUtc =
            DateTime.MinValue;

        private static DateTime slewStoppingStartedUtc =
            DateTime.MinValue;

        /// <summary>
        /// Driver-side state used to track one active MoveAxis operation.
        /// GOTO and MoveAxis are intentionally tracked independently.
        /// </summary>
        private static MoveAxisState moveAxisState =
            MoveAxisState.Idle;

        private static Guid? moveAxisOwnerUniqueId;

        private static bool hasPreviousMoveAxisCoordinates;

        private static double previousMoveAxisRightAscension;
        private static double previousMoveAxisDeclination;

        private static DateTime moveAxisStartedUtc =
            DateTime.MinValue;

        private static bool hasMoveAxisMotionStarted;

        private static DateTime lastMoveAxisMotionUtc =
            DateTime.MinValue;

        private static DateTime moveAxisStoppingStartedUtc =
            DateTime.MinValue;

        /// <summary>
        /// Driver-side state used to prevent overlapping Framing starts
        /// and to arbitrate Framing against other mount motion.
        /// </summary>
        private enum FramingHardwareState
        {
            Idle,
            Active,
            Stopping
        }

        private static FramingHardwareState framingHardwareState =
            FramingHardwareState.Idle;

        private static bool hasPreviousFramingCoordinates;

        private static double previousFramingRightAscension;
        private static double previousFramingDeclination;

        private static DateTime lastFramingMotionUtc =
            DateTime.MinValue;

        /// <summary>
        /// Initializes a new instance of the device Hardware class.
        /// </summary>
        static TelescopeHardware()
        {
            try
            {
                // Create the hardware trace logger in the static initialiser.
                // All other initialisation should go in the InitialiseHardware method.
                tl = new TraceLogger("", "MtsMTS3Telescope.Hardware");

                // DriverProgId has to be set here because ReadProfile uses it to load the Logging Level.
                DriverProgId = Marshal.GenerateProgIdForType(typeof(Telescope)); // Get this device's ProgID so that it can be used to read the Profile configuration values

                // ReadProfile has to go here before anything is written to the log because it applies the Logging Level.
                ReadProfile(); // Read device configuration from the ASCOM Profile store, including the trace state

                LogMessage("TelescopeHardware", $"Static initialiser completed.");
            }
            catch (Exception ex)
            {
                try { LogMessage("TelescopeHardware", $"Initialisation exception: {ex}"); } catch { }
                MessageBox.Show($"TelescopeHardware - {ex.Message}\r\n{ex}", $"Exception creating {Telescope.DriverProgId}", MessageBoxButtons.OK, MessageBoxIcon.Error);
                throw;
            }
        }

        /// <summary>
        /// Place device initialisation code here
        /// </summary>
        /// <remarks>Called every time a new instance of the driver is created.</remarks>
        internal static void InitialiseHardware()
        {
            // This method will be called every time a new ASCOM client loads your driver
            LogMessage("InitialiseHardware", $"Start.");

            // Add any code that you want to run every time a client connects to your driver here

            // Add any code that you only want to run when the first client connects in the if (runOnce == false) block below
            if (runOnce == false)
            {
                LogMessage("InitialiseHardware", $"Starting one-off initialisation.");

                DriverDescription = Telescope.DriverDescription; // Get this device's Chooser description

                LogMessage("InitialiseHardware", $"ProgID: {DriverProgId}, Description: {DriverDescription}");

                connectedState = false; // Initialise connected to false
                utilities = new Util(); //Initialise ASCOM Utilities object
                astroUtilities = new AstroUtils(); // Initialise ASCOM Astronomy Utilities object

                LogMessage("InitialiseHardware", "Completed basic initialisation");

                // Add your own "one off" device initialisation here e.g. validating existence of hardware and setting up communications
                // If you are using a serial COM port you will find the COM port name selected by the user through the setup dialogue in the comPort variable.

                LogMessage("InitialiseHardware", $"One-off initialisation complete.");
                runOnce = true; // Set the flag to ensure that this code is not run again
            }
        }

        internal static HardwareSupportState CaptureSupportState()
        {
            lock (connectionLock)
            {
                return new HardwareSupportState(
                    DateTime.UtcNow,
                    uniqueIds.Count,
                    comPort,
                    connectedState,
                    connectedState && transport != null
                        ? (bool?)transport.IsResponseStreamSynchronized
                        : null,
                    MapSupportGotoState(slewTrackingState),
                    MapSupportMoveAxisState(moveAxisState),
                    MapSupportFramingState(framingHardwareState));
            }
        }

        private static SupportGotoState MapSupportGotoState(
            SlewTrackingState state)
        {
            switch (state)
            {
                case SlewTrackingState.Idle:
                    return SupportGotoState.Idle;
                case SlewTrackingState.Starting:
                    return SupportGotoState.Starting;
                case SlewTrackingState.Moving:
                    return SupportGotoState.Moving;
                case SlewTrackingState.Settling:
                    return SupportGotoState.Settling;
                case SlewTrackingState.Stopping:
                    return SupportGotoState.Stopping;
                default:
                    return SupportGotoState.Unknown;
            }
        }

        private static SupportMoveAxisState MapSupportMoveAxisState(
            MoveAxisState state)
        {
            switch (state)
            {
                case MoveAxisState.Idle:
                    return SupportMoveAxisState.Idle;
                case MoveAxisState.PrimaryPositive:
                    return SupportMoveAxisState.PrimaryPositive;
                case MoveAxisState.PrimaryNegative:
                    return SupportMoveAxisState.PrimaryNegative;
                case MoveAxisState.PrimaryStopping:
                    return SupportMoveAxisState.PrimaryStopping;
                case MoveAxisState.SecondaryPositive:
                    return SupportMoveAxisState.SecondaryPositive;
                case MoveAxisState.SecondaryNegative:
                    return SupportMoveAxisState.SecondaryNegative;
                case MoveAxisState.SecondaryStopping:
                    return SupportMoveAxisState.SecondaryStopping;
                default:
                    return SupportMoveAxisState.Unknown;
            }
        }

        private static SupportFramingState MapSupportFramingState(
            FramingHardwareState state)
        {
            switch (state)
            {
                case FramingHardwareState.Idle:
                    return SupportFramingState.Idle;
                case FramingHardwareState.Active:
                    return SupportFramingState.Active;
                case FramingHardwareState.Stopping:
                    return SupportFramingState.Stopping;
                default:
                    return SupportFramingState.Unknown;
            }
        }

        // PUBLIC COM INTERFACE ITelescopeV4 IMPLEMENTATION

        #region Common properties and methods.

        /// <summary>
        /// Displays the Setup Dialogue form.
        /// If the user clicks the OK button to dismiss the form, then
        /// the new settings are saved, otherwise the old values are reloaded.
        /// THIS IS THE ONLY PLACE WHERE SHOWING USER INTERFACE IS ALLOWED!
        /// </summary>
        public static void SetupDialog()
        {
            string previousComPort = comPort;

            try
            {
                // Don't permit the setup dialogue if already connected
                if (IsConnected)
                {
                    MessageBox.Show(
                        "The MTS-3 driver is already in use by another application.\r\n\r\n" +
                        "Multiple applications can share the connection, so you can connect this application normally.\r\n\r\n" +
                        "Driver settings, including the COM port, cannot be changed until all applications are disconnected.",
                        "MTS-3 Telescope Driver",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);

                    return;
                }

                using (SetupDialogForm F = new SetupDialogForm())
                {
                    var result = F.ShowDialog();
                    if (result == DialogResult.OK)
                    {
                        WriteProfile(); // Persist device configuration values to the ASCOM Profile store
                    }
                }
            }
            finally
            {
                if (!string.Equals(
                        previousComPort,
                        comPort,
                        StringComparison.Ordinal))
                {
                    HardwareSupportStatusEvents.Raise();
                }
            }
        }

        /// <summary>Returns the list of custom action names supported by this driver.</summary>
        /// <value>An ArrayList of strings (SafeArray collection) containing the names of supported actions.</value>
        public static ArrayList SupportedActions
        {
            get
            {
                LogMessage("SupportedActions Get", "Returning empty ArrayList");
                return new ArrayList();
            }
        }

        /// <summary>Invokes the specified device-specific custom action.</summary>
        /// <param name="ActionName">A well known name agreed by interested parties that represents the action to be carried out.</param>
        /// <param name="ActionParameters">List of required parameters or an <see cref="String.Empty">Empty String</see> if none are required.</param>
        /// <returns>A string response. The meaning of returned strings is set by the driver author.
        /// <para>Suppose filter wheels start to appear with automatic wheel changers; new actions could be <c>QueryWheels</c> and <c>SelectWheel</c>. The former returning a formatted list
        /// of wheel names and the second taking a wheel name and making the change, returning appropriate values to indicate success or failure.</para>
        /// </returns>
        public static string Action(string actionName, string actionParameters)
        {
            LogMessage("Action", $"Action {actionName}, parameters {actionParameters} is not implemented");
            throw new MethodNotImplementedException("Action");
        }

        /// <summary>
        /// Transmits an arbitrary string to the device and does not wait for a response.
        /// Optionally, protocol framing characters may be added to the string before transmission.
        /// </summary>
        /// <param name="Command">The literal command string to be transmitted.</param>
        /// <param name="Raw">
        /// if set to <c>true</c> the string is transmitted 'as-is'.
        /// If set to <c>false</c> then protocol framing characters may be added prior to transmission.
        /// </param>
        public static void CommandBlind(string command, bool raw)
        {
            CheckConnected("CommandBlind");
            // Arbitrary device commands are intentionally not exposed by this driver.

            throw new MethodNotImplementedException($"CommandBlind - Command:{command}, Raw: {raw}.");
        }

        /// <summary>
        /// Transmits an arbitrary string to the device and waits for a boolean response.
        /// Optionally, protocol framing characters may be added to the string before transmission.
        /// </summary>
        /// <param name="Command">The literal command string to be transmitted.</param>
        /// <param name="Raw">
        /// if set to <c>true</c> the string is transmitted 'as-is'.
        /// If set to <c>false</c> then protocol framing characters may be added prior to transmission.
        /// </param>
        /// <returns>
        /// Returns the interpreted boolean response received from the device.
        /// </returns>
        public static bool CommandBool(string command, bool raw)
        {
            CheckConnected("CommandBool");
            // Arbitrary device commands are intentionally not exposed by this driver.

            throw new MethodNotImplementedException($"CommandBool - Command:{command}, Raw: {raw}.");
        }

        /// <summary>
        /// Transmits an arbitrary string to the device and waits for a string response.
        /// Optionally, protocol framing characters may be added to the string before transmission.
        /// </summary>
        /// <param name="Command">The literal command string to be transmitted.</param>
        /// <param name="Raw">
        /// if set to <c>true</c> the string is transmitted 'as-is'.
        /// If set to <c>false</c> then protocol framing characters may be added prior to transmission.
        /// </param>
        /// <returns>
        /// Returns the string response received from the device.
        /// </returns>
        public static string CommandString(string command, bool raw)
        {
            CheckConnected("CommandString");
            // Arbitrary device commands are intentionally not exposed by this driver.

            throw new MethodNotImplementedException($"CommandString - Command:{command}, Raw: {raw}.");
        }

        /// <summary>
        /// Deterministically release both managed and unmanaged resources that are used by this class.
        /// </summary>
        /// <remarks>
        /// 
        /// Do not call this method from the Dispose method in your driver class.
        ///
        /// This is because this hardware class is decorated with the <see cref="HardwareClassAttribute"/> attribute and this Dispose() method will be called 
        /// automatically by the  local server executable when it is irretrievably shutting down. This gives you the opportunity to release managed and unmanaged 
        /// resources in a timely fashion and avoid any time delay between local server close down and garbage collection by the .NET runtime.
        ///
        /// For the same reason, do not call the SharedResources.Dispose() method from this method. Any resources used in the static shared resources class
        /// itself should be released in the SharedResources.Dispose() method as usual. The SharedResources.Dispose() method will be called automatically 
        /// by the local server just before it shuts down.
        /// 
        /// </remarks>
        public static void Dispose()
        {
            try
            {
                LogMessage(
                    "Dispose",
                    "Disposing hardware resources and closing down.");
            }
            catch
            {
            }

            lock (connectionLock)
            {
                try
                {
                    if (protocol != null && protocol.IsConnected)
                    {
                        try
                        {
                            if (ShouldStopMotionBeforeFinalDisconnect())
                            {
                                protocol.StopAllMotion();
                            }
                        }
                        finally
                        {
                            protocol.Disconnect();
                        }
                    }
                }
                catch (Exception ex)
                {
                    try
                    {
                        LogMessage(
                            "Dispose",
                            $"Exception while disconnecting MTS-3: {ex}");
                    }
                    catch
                    {
                    }
                }

                try
                {
                    UnsubscribeFromResponseStreamSynchronizationChanges();

                    if (transport != null)
                    {
                        transport.Dispose();
                    }
                }
                catch
                {
                }

                protocol = null;
                transport = null;
                connectedState = false;
                ResetSlewTrackingState();
                ResetMoveAxisState();
                ResetFramingStopMonitoringState();
                framingHardwareState =
                    FramingHardwareState.Idle;
                uniqueIds.Clear();
            }

            try
            {
                tl.Enabled = false;
                tl.Dispose();
                tl = null;
            }
            catch
            {
            }

            try
            {
                utilities.Dispose();
                utilities = null;
            }
            catch
            {
            }

            try
            {
                astroUtilities.Dispose();
                astroUtilities = null;
            }
            catch
            {
            }
        }

        /// <summary>
        /// Determines whether final hardware teardown should send a
        /// stop-all-motion command for an active driver-managed GOTO,
        /// MoveAxis or Framing operation.
        ///
        /// A Stopping state is excluded because its stop command has already
        /// been sent.
        ///
        /// This method does not communicate with the telescope.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static bool ShouldStopMotionBeforeFinalDisconnect()
        {
            return
                slewTrackingState == SlewTrackingState.Starting ||
                slewTrackingState == SlewTrackingState.Moving ||
                slewTrackingState == SlewTrackingState.Settling ||
                moveAxisState == MoveAxisState.PrimaryPositive ||
                moveAxisState == MoveAxisState.PrimaryNegative ||
                moveAxisState == MoveAxisState.SecondaryPositive ||
                moveAxisState == MoveAxisState.SecondaryNegative ||
                framingHardwareState == FramingHardwareState.Active;
        }

        private static bool HasSlewStoppingTimedOut(DateTime nowUtc)
        {
            return SlewStopTimeout.HasTimedOut(
                slewStoppingStartedUtc,
                nowUtc,
                slewStoppingTimeout);
        }

        private static bool HasMoveAxisStartTimedOut(
            DateTime nowUtc)
        {
            return SlewStartTimeout.HasTimedOut(
                moveAxisStartedUtc,
                nowUtc,
                slewStartTimeout);
        }

        private static bool HasMoveAxisStoppingTimedOut(
            DateTime nowUtc)
        {
            return SlewStopTimeout.HasTimedOut(
                moveAxisStoppingStartedUtc,
                nowUtc,
                slewStoppingTimeout);
        }

        private static bool IsMoveAxisStoppingState()
        {
            return
                moveAxisState == MoveAxisState.PrimaryStopping ||
                moveAxisState == MoveAxisState.SecondaryStopping;
        }

        private static bool IsMoveAxisActiveState()
        {
            return
                moveAxisState == MoveAxisState.PrimaryPositive ||
                moveAxisState == MoveAxisState.PrimaryNegative ||
                moveAxisState == MoveAxisState.SecondaryPositive ||
                moveAxisState == MoveAxisState.SecondaryNegative;
        }

        private static bool IsMoveAxisOwnedBy(
            Guid uniqueId)
        {
            return
                moveAxisOwnerUniqueId.HasValue &&
                moveAxisOwnerUniqueId.Value == uniqueId;
        }

        /// <summary>
        /// Stops an active MoveAxis operation when its owning driver instance
        /// disconnects while other ASCOM clients remain connected.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static void StopMoveAxisForDisconnectingOwner(
            Guid uniqueId)
        {
            if (!IsMoveAxisOwnedBy(uniqueId))
            {
                return;
            }

            if (IsMoveAxisActiveState())
            {
                CheckConnected(
                    "StopMoveAxisForDisconnectingOwner");

                LogMessage(
                    "SetConnected",
                    $"MoveAxis owner {uniqueId} is disconnecting while " +
                    "other ASCOM clients remain connected. " +
                    "Sending stop-all-motion command to MTS-3.");

                protocol.StopAllMotion();

                DateTime nowUtc =
                    DateTime.UtcNow;

                ChangeMoveAxisStateToStopping(
                    nowUtc);

                LogMessage(
                    "SetConnected",
                    "Stop-all-motion command sent successfully. " +
                    $"MoveAxis state changed to {moveAxisState}.");
            }
            else
            {
                LogMessage(
                    "SetConnected",
                    $"MoveAxis owner {uniqueId} is disconnecting, but " +
                    $"MoveAxis state is already {moveAxisState}. " +
                    "No additional stop command was sent.");
            }

            moveAxisOwnerUniqueId =
                null;
        }

        /// <summary>
        /// Changes an active MoveAxis state to the matching axis-specific
        /// stopping state and initializes the stopping-monitor timestamps.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static void ChangeMoveAxisStateToStopping(
            DateTime nowUtc)
        {
            switch (moveAxisState)
            {
                case MoveAxisState.PrimaryPositive:
                case MoveAxisState.PrimaryNegative:
                    moveAxisState =
                        MoveAxisState.PrimaryStopping;
                    break;

                case MoveAxisState.SecondaryPositive:
                case MoveAxisState.SecondaryNegative:
                    moveAxisState =
                        MoveAxisState.SecondaryStopping;
                    break;

                case MoveAxisState.PrimaryStopping:
                case MoveAxisState.SecondaryStopping:
                    break;

                case MoveAxisState.Idle:
                    return;

                default:
                    throw new System.InvalidOperationException(
                        $"Unknown MoveAxis state: {moveAxisState}.");
            }

            moveAxisStoppingStartedUtc =
                nowUtc;

            lastMoveAxisMotionUtc =
                nowUtc;
        }
        /// <summary>
        /// Returns true only while the final ASCOM client has departed but
        /// Framing hardware authority is intentionally retained because the
        /// final safety STOP could not be confirmed as sent.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static bool
            HasRetainedFramingFinalDisconnectAuthority()
        {
            return
                uniqueIds.Count == 0 &&
                connectedState &&
                protocol != null &&
                framingHardwareState ==
                    FramingHardwareState.Active;
        }

        /// <summary>
        /// Prevents a new ASCOM connection from replacing retained Framing
        /// hardware authority before the unresolved safety STOP is resolved.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static void EnsureNewConnectionAllowed()
        {
            if (!HasRetainedFramingFinalDisconnectAuthority())
            {
                return;
            }

            throw new ASCOM.InvalidOperationException(
                "A previous Framing final-disconnect safety STOP remains unresolved.");
        }

        /// <summary>
        /// Performs the existing final-disconnect bookkeeping after the
        /// protocol has been disconnected, or when no live protocol remains.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static void
            SubscribeToResponseStreamSynchronizationChanges(
                SerialTransport source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            UnsubscribeFromResponseStreamSynchronizationChanges();

            Action<bool> handler =
                synchronized =>
                    OnResponseStreamSynchronizationChanged(
                        source);

            source.ResponseStreamSynchronizationChanged +=
                handler;

            responseStreamSynchronizationSubscriptionSource =
                source;

            responseStreamSynchronizationChangedHandler =
                handler;
        }

        private static void
            UnsubscribeFromResponseStreamSynchronizationChanges()
        {
            SerialTransport source =
                responseStreamSynchronizationSubscriptionSource;

            Action<bool> handler =
                responseStreamSynchronizationChangedHandler;

            responseStreamSynchronizationSubscriptionSource =
                null;

            responseStreamSynchronizationChangedHandler =
                null;

            if (source != null &&
                handler != null)
            {
                source.ResponseStreamSynchronizationChanged -=
                    handler;
            }
        }

        private static void
            OnResponseStreamSynchronizationChanged(
                SerialTransport source)
        {
            bool raiseSupportStatusChanged;

            lock (connectionLock)
            {
                raiseSupportStatusChanged =
                    connectedState &&
                    ReferenceEquals(
                        transport,
                        source);
            }

            if (raiseSupportStatusChanged)
            {
                HardwareSupportStatusEvents.Raise();
            }
        }
        private static void CompleteFinalDisconnectTeardown()
        {
            UnsubscribeFromResponseStreamSynchronizationChanges();

            if (transport != null)
            {
                transport.Dispose();
            }

            protocol =
                null;

            transport =
                null;

            connectedState =
                false;

            ResetSlewTrackingState();
            ResetMoveAxisState();
            ResetFramingStopMonitoringState();

            framingHardwareState =
                FramingHardwareState.Idle;
        }

        /// <summary>
        /// Retries a Framing safety STOP whose final-disconnect write failed.
        ///
        /// The same idempotent :Q# is retried while the Local Server still
        /// owns the retained protocol. A successful retry is followed by the
        /// deferred hardware disconnect and teardown. The Local Server
        /// lifetime hold is released only after that teardown succeeds.
        /// </summary>
        internal static bool
            TryResolveRetainedFramingFinalDisconnectSafetyStop()
        {
            lock (connectionLock)
            {
                if (!HasRetainedFramingFinalDisconnectAuthority())
                {
                    return false;
                }

                protocol.StopAllMotion();
                protocol.Disconnect();

                CompleteFinalDisconnectTeardown();

                global::ASCOM.LocalServer.Server
                    .DecrementServerLockLock();

                LogMessage(
                    "SetConnected",
                    "Retained Framing final-disconnect safety STOP resolved. " +
                    "Hardware connection teardown completed.");

                return true;
            }
        }
        /// <summary>
        /// Synchronously connects to or disconnects from the hardware
        /// </summary>
        /// <param name="uniqueId">Driver's unique ID</param>
        /// <param name="newState">New state: Connected or Disconnected</param>
        public static void SetConnected(Guid uniqueId, bool newState)
        {
            bool raiseSupportStatusChanged = false;
            string changedGotoState = null;
            string changedMoveAxisState = null;
            bool? changedHardwareConnectionState = null;

            try
            {
                lock (connectionLock)
                {
                    int previousUniqueIdCount = uniqueIds.Count;
                    bool previousConnectedState = connectedState;
                    SlewTrackingState previousSlewTrackingState =
                        slewTrackingState;
                    MoveAxisState previousMoveAxisState =
                        moveAxisState;

                    try
                    {
                        if (newState)
                        {
                            if (uniqueIds.Contains(uniqueId))
                            {
                                LogMessage(
                                    "SetConnected",
                                    "Ignoring connect request because this driver instance is already connected.");

                                return;
                            }

                    if (uniqueIds.Count == 0)
                    {
                        EnsureNewConnectionAllowed();

                        LogMessage(
                            "SetConnected",
                            $"Opening MTS-3 connection on {comPort}.");

                        if (string.IsNullOrWhiteSpace(comPort))
                        {
                            throw new InvalidOperationException(
                                "COMポートが設定されていません。Setup画面でCOMポートを選択してください。");
                        }

                        SerialTransport newTransport = null;

                        try
                        {
                            SerialTransportOptions options =
                            new SerialTransportOptions(comPort);

                            options.TraceMessage =
                                message => LogMessage(
                                    "SerialTransport",
                                    message);

                            options.TraceWireMessage =
                                LogSerialWireMessage;

                            newTransport = new SerialTransport(options);

                            Lx200Protocol newProtocol =
                                new Lx200Protocol(newTransport);

                            newProtocol.Connect();

                            if (!newProtocol.IsConnected)
                            {
                                throw new InvalidOperationException(
                                    $"MTS-3への接続に失敗しました。COMポート: {comPort}");
                            }

                            newProtocol.EnsureLongRightAscensionFormat();

                            transport = newTransport;
                            protocol = newProtocol;
                            connectedState = true;

                            SubscribeToResponseStreamSynchronizationChanges(
                                newTransport);

                            LogMessage(
                                "SetConnected",
                                $"MTS-3 connection opened successfully on {comPort}.");
                        }
                        catch (Exception ex)
                        {
                            UnsubscribeFromResponseStreamSynchronizationChanges();

                            if (newTransport != null)
                            {
                                try
                                {
                                    newTransport.Dispose();
                                }
                                catch
                                {
                                }
                            }

                            transport = null;
                            protocol = null;
                            connectedState = false;

                            LogMessage(
                                "SetConnected",
                                $"MTS-3 connection failed on {comPort}: {ex}");

                            throw;
                        }
                    }
                    else
                    {
                        LogMessage(
                            "SetConnected",
                            "Hardware connection is already open for another ASCOM client.");
                    }

                    uniqueIds.Add(uniqueId);

                    LogMessage(
                        "SetConnected",
                        $"Unique id {uniqueId} added to the connection list.");
                        }
                        else
                        {
                            if (!uniqueIds.Contains(uniqueId))
                            {
                                LogMessage(
                                    "SetConnected",
                                    "Ignoring disconnect request because this driver instance is already disconnected.");

                                return;
                            }

                    if (uniqueIds.Count > 1 &&
                        IsMoveAxisOwnedBy(uniqueId))
                    {
                        StopMoveAxisForDisconnectingOwner(
                            uniqueId);
                    }

                    uniqueIds.Remove(uniqueId);

                    LogMessage(
                        "SetConnected",
                        $"Unique id {uniqueId} removed from the connection list.");

                    if (uniqueIds.Count == 0)
                    {
                        LogMessage(
                            "SetConnected",
                            "Closing the MTS-3 hardware connection.");

                        bool retainFramingFinalDisconnectAuthority =
                            false;

                        try
                        {
                            if (protocol != null && protocol.IsConnected)
                            {
                                if (ShouldStopMotionBeforeFinalDisconnect())
                                {
                                    try
                                    {
                                        protocol.StopAllMotion();
                                    }
                                    catch
                                    {
                                        if (framingHardwareState ==
                                            FramingHardwareState.Active)
                                        {
                                            global::ASCOM.LocalServer.Server
                                                .IncrementServerLockCount();

                                            retainFramingFinalDisconnectAuthority =
                                                true;

                                            LogMessage(
                                                "SetConnected",
                                                "Framing final-disconnect safety STOP failed. " +
                                                "Retaining hardware authority for server-owned retry.");
                                        }

                                        throw;
                                    }
                                }

                                protocol.Disconnect();
                            }
                        }
                        finally
                        {
                            if (!retainFramingFinalDisconnectAuthority)
                            {
                                CompleteFinalDisconnectTeardown();
                            }
                        }

                        if (!retainFramingFinalDisconnectAuthority)
                        {
                            LogMessage(
                                "SetConnected",
                                "MTS-3 hardware connection closed.");
                        }
                    }
                    else
                    {
                        LogMessage(
                            "SetConnected",
                            "Other ASCOM clients remain connected, so the hardware connection stays open.");
                    }
                        }

                        LogMessage(
                            "SetConnected",
                            $"Connected ASCOM client count: {uniqueIds.Count}");
                    }
                    finally
                    {
                        raiseSupportStatusChanged =
                            previousUniqueIdCount != uniqueIds.Count ||
                            previousConnectedState != connectedState ||
                            previousSlewTrackingState != slewTrackingState ||
                            previousMoveAxisState != moveAxisState;

                        if (previousSlewTrackingState != slewTrackingState)
                        {
                            changedGotoState =
                                slewTrackingState.ToString();
                        }

                        if (previousMoveAxisState != moveAxisState)
                        {
                            changedMoveAxisState =
                                moveAxisState.ToString();
                        }

                        if (previousConnectedState != connectedState)
                        {
                            changedHardwareConnectionState =
                                connectedState;
                        }
                    }
                }
            }
            finally
            {
                if (changedHardwareConnectionState.HasValue)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseHardwareConnectionChanged(
                            changedHardwareConnectionState.Value);
                }

                if (changedGotoState != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseGotoStateChanged(
                            changedGotoState);
                }

                if (changedMoveAxisState != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseMoveAxisStateChanged(
                            changedMoveAxisState);
                }

                if (raiseSupportStatusChanged)
                {
                    HardwareSupportStatusEvents.Raise();
                }
            }
        }

        /// <summary>
        /// Returns a description of the device, such as manufacturer and model number. Any ASCII characters may be used.
        /// </summary>
        /// <value>The description.</value>
        public static string Description
        {
            get
            {
                LogMessage("Description Get", DriverDescription);
                return DriverDescription;
            }
        }

        private static Version GetDriverReleaseVersion()
        {
            System.Reflection.AssemblyInformationalVersionAttribute versionAttribute =
                (System.Reflection.AssemblyInformationalVersionAttribute)
                    Attribute.GetCustomAttribute(
                        System.Reflection.Assembly.GetExecutingAssembly(),
                        typeof(System.Reflection.AssemblyInformationalVersionAttribute));

            return new Version(
                versionAttribute.InformationalVersion);
        }

        /// <summary>
        /// Descriptive and version information about this ASCOM driver.
        /// </summary>
        public static string DriverInfo
        {
            get
            {
                Version version =
                    GetDriverReleaseVersion();

                string driverInfo =
                    $"ASCOM telescope driver for the MTS-3 controller. " +
                    $"Version: {version}";

                LogMessage("DriverInfo Get", driverInfo);
                return driverInfo;
            }
        }

        /// <summary>
        /// A string containing only the major and minor version of the driver formatted as 'm.n'.
        /// </summary>
        public static string DriverVersion
        {
            get
            {
                Version version =
                    GetDriverReleaseVersion();

                string driverVersion =
                    $"{version.Major}.{version.Minor}";

                LogMessage("DriverVersion Get", driverVersion);
                return driverVersion;
            }
        }

        /// <summary>
        /// The interface version number that this device supports.
        /// </summary>
        public static short InterfaceVersion
        {
            // set by the driver wizard
            get
            {
                LogMessage("InterfaceVersion Get", "4");
                return Convert.ToInt16("4");
            }
        }

        /// <summary>
        /// The short name of the driver, for display purposes
        /// </summary>
        public static string Name
        {
            get
            {
                const string name = "MTS-3 Telescope";
                LogMessage("Name Get", name);
                return name;
            }
        }

        #endregion

        #region ITelescope Implementation

        /// <summary>
        /// Stops a GOTO, MoveAxis, or Framing operation in progress.
        /// </summary>
        internal static void AbortSlew()
        {
            bool raiseSupportStatusChanged = false;
            string changedGotoState = null;
            string changedMoveAxisState = null;

            try
            {
                lock (connectionLock)
                {
                    SlewTrackingState previousSlewTrackingState =
                        slewTrackingState;
                    MoveAxisState previousMoveAxisState =
                        moveAxisState;

                    try
                    {
                        CheckConnected("AbortSlew");

                DateTime nowUtc =
                    DateTime.UtcNow;

                bool gotoStopping =
                    slewTrackingState == SlewTrackingState.Stopping;

                bool moveAxisStopping =
                    IsMoveAxisStoppingState();

                bool framingStopping =
                    framingHardwareState ==
                        FramingHardwareState.Stopping;

                bool everyActiveOperationAlreadyStopping =
                    (slewTrackingState == SlewTrackingState.Idle ||
                     gotoStopping) &&
                    (moveAxisState == MoveAxisState.Idle ||
                     moveAxisStopping) &&
                    (framingHardwareState == FramingHardwareState.Idle ||
                     framingStopping);

                if ((gotoStopping ||
                     moveAxisStopping ||
                     framingStopping) &&
                    everyActiveOperationAlreadyStopping)
                {
                    bool stoppingTimedOut =
                        (gotoStopping &&
                         HasSlewStoppingTimedOut(nowUtc)) ||
                        (moveAxisStopping &&
                         HasMoveAxisStoppingTimedOut(nowUtc));

                    if (!stoppingTimedOut)
                    {
                        LogMessage(
                            "AbortSlew",
                            "Stop-all-motion command was already sent. " +
                            "Waiting for coordinate monitoring to confirm " +
                            "that movement has stopped. " +
                            $"Current GOTO state: {slewTrackingState}, " +
                            $"MoveAxis state: {moveAxisState}.");

                        return;
                    }

                    LogMessage(
                        "AbortSlew",
                        "A stop-all-motion timeout elapsed while an operation " +
                        "was still Stopping. Resending the stop-all-motion " +
                        "command to MTS-3. " +
                        $"Current GOTO state: {slewTrackingState}, " +
                        $"MoveAxis state: {moveAxisState}.");

                    protocol.StopAllMotion();

                    if (gotoStopping)
                    {
                        slewStoppingStartedUtc =
                            nowUtc;

                        lastSlewMotionUtc =
                            nowUtc;
                    }

                    if (moveAxisStopping)
                    {
                        moveAxisStoppingStartedUtc =
                            nowUtc;

                        lastMoveAxisMotionUtc =
                            nowUtc;
                    }

                    LogMessage(
                        "AbortSlew",
                        "Stop-all-motion command resent successfully. " +
                        $"GOTO state: {slewTrackingState}, " +
                        $"MoveAxis state: {moveAxisState}.");

                    return;
                }

                bool gotoActive =
                    slewTrackingState != SlewTrackingState.Idle;

                bool moveAxisActive =
                    moveAxisState != MoveAxisState.Idle;

                bool framingActive =
                    framingHardwareState ==
                        FramingHardwareState.Active;

                LogMessage(
                    "AbortSlew",
                    "Sending stop-all-motion command to MTS-3. " +
                    $"Current GOTO state: {slewTrackingState}, " +
                    $"MoveAxis state: {moveAxisState}.");

                protocol.StopAllMotion();

                if (!gotoActive &&
                    !moveAxisActive &&
                    !framingActive)
                {
                    // A stop command is still sent for safety, but there is no
                    // driver-managed operation whose completion must be monitored.
                    ResetSlewTrackingState();
                    ResetMoveAxisState();

                    LogMessage(
                        "AbortSlew",
                        "Stop-all-motion command sent successfully. " +
                        "No driver-managed GOTO or MoveAxis operation was active, " +
                        "so both states remain Idle.");

                    return;
                }

                // Keep Slewing true until coordinate monitoring confirms
                // that movement has stopped.
                if (gotoActive)
                {
                    slewTrackingState =
                        SlewTrackingState.Stopping;

                    slewStoppingStartedUtc =
                        nowUtc;

                    lastSlewMotionUtc =
                        nowUtc;
                }

                if (moveAxisActive)
                {
                    ChangeMoveAxisStateToStopping(
                        nowUtc);
                }

                if (framingActive)
                {
                    ResetFramingStopMonitoringState();

                    framingHardwareState =
                        FramingHardwareState.Stopping;
                }

                        LogMessage(
                            "AbortSlew",
                            "Stop-all-motion command sent successfully. " +
                            $"GOTO state: {slewTrackingState}, " +
                            $"MoveAxis state: {moveAxisState}.");
                    }
                    finally
                    {
                        raiseSupportStatusChanged =
                            previousSlewTrackingState != slewTrackingState ||
                            previousMoveAxisState != moveAxisState;

                        if (previousSlewTrackingState != slewTrackingState)
                        {
                            changedGotoState =
                                slewTrackingState.ToString();
                        }

                        if (previousMoveAxisState != moveAxisState)
                        {
                            changedMoveAxisState =
                                moveAxisState.ToString();
                        }
                    }
                }
            }
            finally
            {
                if (changedGotoState != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseGotoStateChanged(
                            changedGotoState);
                }

                if (changedMoveAxisState != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseMoveAxisStateChanged(
                            changedMoveAxisState);
                }

                if (raiseSupportStatusChanged)
                {
                    HardwareSupportStatusEvents.Raise();
                }
            }
        }
        /// <summary>
        /// The alignment mode of the mount (Alt/Az, Polar, German Polar).
        /// </summary>
        internal static AlignmentModes AlignmentMode
        {
            get
            {
                const AlignmentModes alignmentMode =
                    AlignmentModes.algGermanPolar;

                LogMessage(
                    "AlignmentMode Get",
                    alignmentMode.ToString());

                return alignmentMode;
            }
        }

        /// <summary>
        /// The Altitude above the local horizon of the telescope's current position (degrees, positive up)
        /// </summary>
        internal static double Altitude
        {
            get
            {
                LogMessage("Altitude", "Not implemented");
                throw new PropertyNotImplementedException("Altitude", false);
            }
        }

        /// <summary>
        /// The area of the telescope's aperture, taking into account any obstructions (square meters)
        /// </summary>
        internal static double ApertureArea
        {
            get
            {
                LogMessage("ApertureArea Get", "Not implemented");
                throw new PropertyNotImplementedException("ApertureArea", false);
            }
        }

        /// <summary>
        /// The telescope's effective aperture diameter (meters)
        /// </summary>
        internal static double ApertureDiameter
        {
            get
            {
                LogMessage("ApertureDiameter Get", "Not implemented");
                throw new PropertyNotImplementedException("ApertureDiameter", false);
            }
        }

        /// <summary>
        /// True if the telescope is stopped in the Home position. Set only following a <see cref="FindHome"></see> operation,
        /// and reset with any slew operation. This property must be False if the telescope does not support homing.
        /// </summary>
        internal static bool AtHome
        {
            get
            {
                LogMessage("AtHome", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if the telescope has been put into the parked state by the seee <see cref="Park" /> method. Set False by calling the Unpark() method.
        /// </summary>
        internal static bool AtPark
        {
            get
            {
                LogMessage("AtPark", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// Determine the rates at which the telescope may be moved about the specified axis by the <see cref="MoveAxis" /> method.
        /// </summary>
        /// <param name="Axis">The axis about which rate information is desired (TelescopeAxes value)</param>
        /// <returns>Collection of <see cref="IRate" /> rate objects</returns>
        internal static IAxisRates AxisRates(TelescopeAxes Axis)
        {
            LogMessage("AxisRates", "Get - " + Axis.ToString());
            return new AxisRates(Axis);
        }

        /// <summary>
        /// The azimuth at the local horizon of the telescope's current position (degrees, North-referenced, positive East/clockwise).
        /// </summary>
        internal static double Azimuth
        {
            get
            {
                LogMessage("Azimuth Get", "Not implemented");
                throw new PropertyNotImplementedException("Azimuth", false);
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed finding its home position (<see cref="FindHome" /> method).
        /// </summary>
        internal static bool CanFindHome
        {
            get
            {
                LogMessage("CanFindHome", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if this telescope can move the requested axis
        /// </summary>
        internal static bool CanMoveAxis(TelescopeAxes Axis)
        {
            LogMessage("CanMoveAxis", "Get - " + Axis.ToString());
            switch (Axis)
            {
                case TelescopeAxes.axisPrimary: return true;
                case TelescopeAxes.axisSecondary: return true;
                case TelescopeAxes.axisTertiary: return false;
                default: throw new InvalidValueException("CanMoveAxis", Axis.ToString(), "0 to 2");
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed parking (<see cref="Park" />method)
        /// </summary>
        internal static bool CanPark
        {
            get
            {
                LogMessage("CanPark", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if this telescope is capable of software-pulsed guiding (via the <see cref="PulseGuide" /> method)
        /// </summary>
        internal static bool CanPulseGuide
        {
            get
            {
                LogMessage("CanPulseGuide", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if the <see cref="DeclinationRate" /> property can be changed to provide offset tracking in the declination axis.
        /// </summary>
        internal static bool CanSetDeclinationRate
        {
            get
            {
                LogMessage("CanSetDeclinationRate", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if the guide rate properties used for <see cref="PulseGuide" /> can ba adjusted.
        /// </summary>
        internal static bool CanSetGuideRates
        {
            get
            {
                LogMessage("CanSetGuideRates", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed setting of its park position (<see cref="SetPark" /> method)
        /// </summary>
        internal static bool CanSetPark
        {
            get
            {
                LogMessage("CanSetPark", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if the <see cref="SideOfPier" /> property can be set, meaning that the mount can be forced to flip.
        /// </summary>
        internal static bool CanSetPierSide
        {
            get
            {
                LogMessage("CanSetPierSide", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if the <see cref="RightAscensionRate" /> property can be changed to provide offset tracking in the right ascension axis.
        /// </summary>
        internal static bool CanSetRightAscensionRate
        {
            get
            {
                LogMessage("CanSetRightAscensionRate", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if the <see cref="Tracking" /> property can be changed, turning telescope sidereal tracking on and off.
        /// </summary>
        internal static bool CanSetTracking
        {
            get
            {
                LogMessage("CanSetTracking", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed slewing (synchronous or asynchronous) to equatorial coordinates
        /// </summary>
        internal static bool CanSlew
        {
            get
            {
                LogMessage(
                    "CanSlew",
                    "Get - " + equatorialSlewEnabled.ToString());

                return equatorialSlewEnabled;
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed slewing (synchronous or asynchronous) to local horizontal coordinates
        /// </summary>
        internal static bool CanSlewAltAz
        {
            get
            {
                LogMessage("CanSlewAltAz", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed asynchronous slewing to local horizontal coordinates
        /// </summary>
        internal static bool CanSlewAltAzAsync
        {
            get
            {
                LogMessage("CanSlewAltAzAsync", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed asynchronous slewing to equatorial coordinates.
        /// </summary>
        internal static bool CanSlewAsync
        {
            get
            {
                LogMessage(
                    "CanSlewAsync",
                    "Get - " + equatorialSlewEnabled.ToString());

                return equatorialSlewEnabled;
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed syncing to equatorial coordinates.
        /// </summary>
        internal static bool CanSync
        {
            get
            {
                LogMessage(
                    "CanSync",
                    "Get - " + equatorialSyncEnabled.ToString());

                return equatorialSyncEnabled;
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed syncing to local horizontal coordinates
        /// </summary>
        internal static bool CanSyncAltAz
        {
            get
            {
                LogMessage("CanSyncAltAz", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed unparking (<see cref="Unpark" /> method).
        /// </summary>
        internal static bool CanUnpark
        {
            get
            {
                LogMessage("CanUnpark", "Get - " + false.ToString());
                return false;
            }
        }

        /// <summary>
        /// The declination (degrees) of the telescope's current equatorial coordinates, in the coordinate system given by the <see cref="EquatorialSystem" /> property.
        /// Reading the property will raise an error if the value is unavailable.
        /// </summary>
        internal static double Declination
        {
            get
            {
                lock (connectionLock)
                {
                    CheckConnected("Declination Get");

                    double declination =
                        protocol.GetDeclinationDegrees();

                    LogMessage(
                        "Declination Get",
                        utilities.DegreesToDMS(
                            declination,
                            ":",
                            ":",
                            ""));

                    return declination;
                }
            }
        }

        /// <summary>
        /// The declination tracking rate (arcseconds per SI second, default = 0.0)
        /// </summary>
        internal static double DeclinationRate
        {
            get
            {
                double declination = 0.0;
                LogMessage("DeclinationRate", "Get - " + declination.ToString());
                return declination;
            }
            set
            {
                LogMessage("DeclinationRate Set", "Not implemented");
                throw new PropertyNotImplementedException("DeclinationRate", true);
            }
        }

        /// <summary>
        /// Predict side of pier for German equatorial mounts at the provided coordinates
        /// </summary>
        internal static PierSide DestinationSideOfPier(double RightAscension, double Declination)
        {
            LogMessage("DestinationSideOfPier Get", "Not implemented");
            throw new MethodNotImplementedException("DestinationSideOfPier");
        }

        /// <summary>
        /// True if the telescope or driver applies atmospheric refraction to coordinates.
        /// </summary>
        internal static bool DoesRefraction
        {
            get
            {
                const bool doesRefraction = false;
                LogMessage(
                    "DoesRefraction Get",
                    doesRefraction.ToString());
                return doesRefraction;
            }
            set
            {
                if (value)
                {
                    LogMessage(
                        "DoesRefraction Set",
                        "True is not supported");

                    throw new PropertyNotImplementedException(
                        "DoesRefraction",
                        true);
                }

                LogMessage(
                    "DoesRefraction Set",
                    "False accepted; refraction is not applied");
            }
        }

        /// <summary>
        /// Equatorial coordinate system used by this telescope (e.g. Topocentric or J2000).
        /// </summary>
        internal static EquatorialCoordinateType EquatorialSystem
        {
            get
            {
                EquatorialCoordinateType equatorialSystem = EquatorialCoordinateType.equTopocentric;
                LogMessage("EquatorialSystem", "Get - " + equatorialSystem.ToString());
                return equatorialSystem;
            }
        }

        /// <summary>
        /// Locates the telescope's "home" position (synchronous)
        /// </summary>
        internal static void FindHome()
        {
            LogMessage("FindHome", "Not implemented");
            throw new MethodNotImplementedException("FindHome");
        }

        /// <summary>
        /// The telescope's focal length, meters
        /// </summary>
        internal static double FocalLength
        {
            get
            {
                LogMessage("FocalLength Get", "Not implemented");
                throw new PropertyNotImplementedException("FocalLength", false);
            }
        }

        /// <summary>
        /// The current Declination movement rate offset for telescope guiding (degrees/sec)
        /// </summary>
        internal static double GuideRateDeclination
        {
            get
            {
                LogMessage("GuideRateDeclination Get", "Not implemented");
                throw new PropertyNotImplementedException("GuideRateDeclination", false);
            }
            set
            {
                LogMessage("GuideRateDeclination Set", "Not implemented");
                throw new PropertyNotImplementedException("GuideRateDeclination", true);
            }
        }

        /// <summary>
        /// The current Right Ascension movement rate offset for telescope guiding (degrees/sec)
        /// </summary>
        internal static double GuideRateRightAscension
        {
            get
            {
                LogMessage("GuideRateRightAscension Get", "Not implemented");
                throw new PropertyNotImplementedException("GuideRateRightAscension", false);
            }
            set
            {
                LogMessage("GuideRateRightAscension Set", "Not implemented");
                throw new PropertyNotImplementedException("GuideRateRightAscension", true);
            }
        }

        /// <summary>
        /// True if a <see cref="PulseGuide" /> command is in progress, False otherwise
        /// </summary>
        internal static bool IsPulseGuiding
        {
            get
            {
                // PulseGuide is intentionally unsupported; guiding is performed through ST-4.
                return false;
            }
        }

        /// <summary>
        /// Move the telescope in one axis at the given rate.
        /// </summary>
        /// <param name="uniqueId">The unique ID of the driver instance making the request</param>
        /// <param name="Axis">The physical axis about which movement is desired</param>
        /// <param name="Rate">The rate of motion (deg/sec) about the specified axis</param>
        internal static void MoveAxis(
            Guid uniqueId,
            TelescopeAxes Axis,
            double Rate)
        {
            bool raiseSupportStatusChanged = false;
            string changedMoveAxisState = null;
            string incidentDetail = null;

            try
            {
                lock (connectionLock)
                {
                    MoveAxisState previousMoveAxisState =
                        moveAxisState;

                    try
                    {
                        CheckConnected("MoveAxis");

                MoveAxisAxis requestedAxis;

                switch (Axis)
                {
                    case TelescopeAxes.axisPrimary:
                        requestedAxis =
                            MoveAxisAxis.Primary;
                        break;

                    case TelescopeAxes.axisSecondary:
                        requestedAxis =
                            MoveAxisAxis.Secondary;
                        break;

                    case TelescopeAxes.axisTertiary:
                    default:
                        LogMessage(
                            "MoveAxis",
                            $"Rejected unsupported axis: {Axis}.");

                        throw new InvalidValueException(
                            "MoveAxis Axis",
                            Axis.ToString(),
                            "axisPrimary or axisSecondary");
                }

                if (!MoveAxisRatePolicy.IsSupported(Rate))
                {
                    string supportedRate =
                        MoveAxisRatePolicy
                            .SupportedRateDegreesPerSecond
                            .ToString(
                                "R",
                                CultureInfo.InvariantCulture);

                    string requestedRate =
                        Rate.ToString(
                            "R",
                            CultureInfo.InvariantCulture);

                    LogMessage(
                        "MoveAxis",
                        $"Rejected unsupported rate: {requestedRate} degrees/second. " +
                        $"Supported values are 0, +{supportedRate} and -{supportedRate}.");

                    throw new InvalidValueException(
                        "MoveAxis Rate",
                        requestedRate,
                        $"0, +{supportedRate} or -{supportedRate} degrees/second");
                }

                if (Rate != 0.0 &&
                    framingHardwareState != FramingHardwareState.Idle)
                {
                    LogMessage(
                        "MoveAxis",
                        $"Rejected non-zero request because Framing state is " +
                        $"{framingHardwareState}.");

                    throw new ASCOM.InvalidOperationException(
                        "MoveAxis cannot start while a Framing operation is in progress.");
                }

                if (Rate != 0.0 &&
                    slewTrackingState != SlewTrackingState.Idle)
                {
                    LogMessage(
                        "MoveAxis",
                        $"Rejected non-zero request because GOTO state is " +
                        $"{slewTrackingState}.");

                    throw new ASCOM.InvalidOperationException(
                        "MoveAxis cannot start while a GOTO operation is in progress.");
                }

                if (Rate != 0.0 &&
                    IsMoveAxisActiveState() &&
                    moveAxisOwnerUniqueId.HasValue &&
                    moveAxisOwnerUniqueId.Value != uniqueId)
                {
                    LogMessage(
                        "MoveAxis",
                        $"Rejected non-zero request from client {uniqueId} because " +
                        $"the active MoveAxis operation is owned by client " +
                        $"{moveAxisOwnerUniqueId.Value}.");

                    throw new ASCOM.InvalidOperationException(
                        "Another ASCOM client owns the active MoveAxis operation.");
                }

                MoveAxisRequestDecision decision =
                    MoveAxisRequestPolicy.Evaluate(
                        moveAxisState,
                        requestedAxis,
                        Rate);

                LogMessage(
                    "MoveAxis",
                    $"Client: {uniqueId}, " +
                    $"Axis: {Axis}, " +
                    $"Rate: {Rate.ToString("R", CultureInfo.InvariantCulture)}, " +
                    $"Current state: {moveAxisState}, " +
                    $"Decision: {decision}.");

                switch (decision)
                {
                    case MoveAxisRequestDecision.NoOperation:
                        LogMessage(
                            "MoveAxis",
                            "The request requires no command or state change.");

                        return;

                    case MoveAxisRequestDecision.Reject:
                        LogMessage(
                            "MoveAxis",
                            "The request would change the active axis or direction " +
                            "without first stopping.");

                        throw new ASCOM.InvalidOperationException(
                            "Stop the active MoveAxis operation with rate 0 and " +
                            "wait until Slewing is False before changing axis " +
                            "or direction.");

                    case MoveAxisRequestDecision.Stop:
                    {
                        DateTime stopRequestedUtc =
                            DateTime.UtcNow;

                        LogMessage(
                            "MoveAxis",
                            $"Sending stop-all-motion command for " +
                            $"{moveAxisState}.");

                        // Only one MoveAxis axis is permitted and GOTO is blocked
                        // while MoveAxis is active. Therefore the tested :Q#
                        // command cannot interrupt another driver-managed motion.
                        protocol.StopAllMotion();

                        ChangeMoveAxisStateToStopping(
                            stopRequestedUtc);

                        LogMessage(
                            "MoveAxis",
                            "Stop-all-motion command sent successfully. " +
                            $"MoveAxis state changed to {moveAxisState}.");

                        return;
                    }

                    case MoveAxisRequestDecision.Start:
                    {
                        double initialRightAscension =
                            protocol.GetRightAscensionHours();

                        double initialDeclination =
                            protocol.GetDeclinationDegrees();

                        LogMessage(
                            "MoveAxis",
                            "Selecting LX200 Find speed.");

                        protocol.SelectFindSpeed();

                        DateTime startedUtc =
                            DateTime.UtcNow;

                        ResetMoveAxisState();

                        if (requestedAxis == MoveAxisAxis.Primary)
                        {
                            moveAxisState =
                                Rate > 0.0
                                    ? MoveAxisState.PrimaryPositive
                                    : MoveAxisState.PrimaryNegative;
                        }
                        else
                        {
                            moveAxisState =
                                Rate > 0.0
                                    ? MoveAxisState.SecondaryPositive
                                    : MoveAxisState.SecondaryNegative;
                        }

                        moveAxisOwnerUniqueId =
                            uniqueId;

                        StoreMoveAxisCoordinates(
                            initialRightAscension,
                            initialDeclination);

                        moveAxisStartedUtc =
                            startedUtc;

                        hasMoveAxisMotionStarted =
                            false;

                        lastMoveAxisMotionUtc =
                            startedUtc;

                        moveAxisStoppingStartedUtc =
                            DateTime.MinValue;

                        LogMessage(
                            "MoveAxis",
                            $"Starting {moveAxisState}. " +
                            $"Initial RA: " +
                            $"{initialRightAscension.ToString("R", CultureInfo.InvariantCulture)} hours, " +
                            $"initial Dec: " +
                            $"{initialDeclination.ToString("R", CultureInfo.InvariantCulture)} degrees.");

                        try
                        {
                            if (requestedAxis == MoveAxisAxis.Primary)
                            {
                                if (Rate > 0.0)
                                {
                                    protocol.MoveEast();
                                }
                                else
                                {
                                    protocol.MoveWest();
                                }
                            }
                            else
                            {
                                if (Rate > 0.0)
                                {
                                    protocol.MoveNorth();
                                }
                                else
                                {
                                    protocol.MoveSouth();
                                }
                            }
                        }
                        catch (Exception startException)
                        {
                            DateTime failureUtc =
                                DateTime.UtcNow;

                            try
                            {
                                LogMessage(
                                    "MoveAxis",
                                    "The directional MoveAxis command failed or its " +
                                    $"completion is uncertain: {startException}");
                            }
                            catch
                            {
                            }

                            bool safetyStopCommandSent =
                                false;

                            try
                            {
                                protocol.StopAllMotion();

                                safetyStopCommandSent =
                                    true;
                            }
                            catch (Exception stopException)
                            {
                                try
                                {
                                    LogMessage(
                                        "MoveAxis",
                                        "The safety stop command also failed. " +
                                        $"Physical motion may be unknown: {stopException}");
                                }
                                catch
                                {
                                }
                            }

                            incidentDetail =
                                safetyStopCommandSent
                                    ? "SafetyStopCommandSent"
                                    : "SafetyStopCommandFailed";

                            if (safetyStopCommandSent)
                            {
                                try
                                {
                                    ChangeMoveAxisStateToStopping(
                                        failureUtc);
                                }
                                catch (Exception stateException)
                                {
                                    try
                                    {
                                        LogMessage(
                                            "MoveAxis",
                                            "The stop-all-motion command was sent after the " +
                                            "MoveAxis start failure, but the driver state " +
                                            "could not be changed to stopping. " +
                                            $"Motion state tracking may be uncertain: {stateException}");
                                    }
                                    catch
                                    {
                                    }
                                }

                                try
                                {
                                    LogMessage(
                                        "MoveAxis",
                                        "Stop-all-motion command sent after the " +
                                        "MoveAxis start failure.");
                                }
                                catch
                                {
                                }
                            }

                            throw;
                        }

                        LogMessage(
                            "MoveAxis",
                            $"MoveAxis start command sent successfully. " +
                            $"State: {moveAxisState}, owner: {moveAxisOwnerUniqueId}.");

                        return;
                    }

                        default:
                            throw new System.InvalidOperationException(
                                $"Unknown MoveAxis request decision: {decision}.");
                    }
                    }
                    finally
                    {
                        raiseSupportStatusChanged =
                            previousMoveAxisState != moveAxisState;

                        if (previousMoveAxisState != moveAxisState)
                        {
                            changedMoveAxisState =
                                moveAxisState.ToString();
                        }
                    }
                }
            }
            finally
            {
                if (incidentDetail != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseIncidentOccurred(
                            "MoveAxisStartFailedOrUncertain",
                            incidentDetail);
                }

                if (changedMoveAxisState != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseMoveAxisStateChanged(
                            changedMoveAxisState);
                }

                if (raiseSupportStatusChanged)
                {
                    HardwareSupportStatusEvents.Raise();
                }
            }
        }


        /// <summary>
        /// Attempts to start one Framing motion through the shared
        /// hardware-control boundary.
        /// </summary>
        internal static bool TryStartFraming(
            FramingStartWireMessage message)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            bool raiseSupportStatusChanged =
                false;

            try
            {
                lock (connectionLock)
                {
                    if (!connectedState ||
                        protocol == null)
                    {
                        return false;
                    }

                    if (slewTrackingState != SlewTrackingState.Idle ||
                        moveAxisState != MoveAxisState.Idle ||
                        framingHardwareState != FramingHardwareState.Idle)
                    {
                        return false;
                    }

                    bool isFine =
                        message.Speed ==
                            FramingWireProtocol.SpeedFine;

                    bool isFast =
                        message.Speed ==
                            FramingWireProtocol.SpeedFast;

                    if (!isFine &&
                        !isFast)
                    {
                        return false;
                    }

                    bool isPrimary =
                        message.Axis ==
                            FramingWireProtocol.AxisPrimary;

                    bool isSecondary =
                        message.Axis ==
                            FramingWireProtocol.AxisSecondary;

                    if (!isPrimary &&
                        !isSecondary)
                    {
                        return false;
                    }

                    bool isPositive =
                        message.Direction ==
                            FramingWireProtocol.DirectionPositive;

                    bool isNegative =
                        message.Direction ==
                            FramingWireProtocol.DirectionNegative;

                    if (!isPositive &&
                        !isNegative)
                    {
                        return false;
                    }

                    if (isFine)
                    {
                        protocol.SelectCenterSpeed();
                    }
                    else
                    {
                        protocol.SelectFindSpeed();
                    }

                    // Enter Active before the directional command. If that
                    // command fails, physical motion is uncertain, so the
                    // hardware state must not silently return to Idle.
                    framingHardwareState =
                        FramingHardwareState.Active;

                    raiseSupportStatusChanged =
                        true;

                    if (isPrimary)
                    {
                        if (isPositive)
                        {
                            protocol.MoveEast();
                        }
                        else
                        {
                            protocol.MoveWest();
                        }
                    }
                    else
                    {
                        if (isPositive)
                        {
                            protocol.MoveNorth();
                        }
                        else
                        {
                            protocol.MoveSouth();
                        }
                    }

                    return true;
                }
            }
            finally
            {
                if (raiseSupportStatusChanged)
                {
                    HardwareSupportStatusEvents.Raise();
                }
            }
        }

        /// <summary>
        /// Requests a stop for the current Framing hardware motion.
        ///
        /// A successful stop command changes Active to Stopping.
        /// Stopping does not mean that physical motion has been confirmed
        /// to have ceased.
        /// </summary>
        internal static void StopFraming()
        {
            bool raiseSupportStatusChanged =
                false;

            try
            {
                lock (connectionLock)
                {
                    if (HasRetainedFramingFinalDisconnectAuthority())
                    {
                        throw new System.InvalidOperationException(
                            "Framing final-disconnect safety STOP remains unresolved.");
                    }

                    switch (framingHardwareState)
                    {
                        case FramingHardwareState.Idle:
                        case FramingHardwareState.Stopping:
                            return;

                        case FramingHardwareState.Active:
                            break;

                        default:
                            throw new System.InvalidOperationException(
                                $"Unknown Framing hardware state: {framingHardwareState}.");
                    }

                    CheckConnected(
                        "StopFraming");

                    protocol.StopAllMotion();

                    ResetFramingStopMonitoringState();

                    framingHardwareState =
                        FramingHardwareState.Stopping;

                    raiseSupportStatusChanged =
                        true;

                    LogMessage(
                        "StopFraming",
                        "Stop-all-motion command sent successfully. " +
                        "Framing hardware state changed from Active to Stopping.");
                }
            }
            finally
            {
                if (raiseSupportStatusChanged)
                {
                    HardwareSupportStatusEvents.Raise();
                }
            }
        }

        /// <summary>
        /// Performs one synchronous Framing physical-stop progress check.
        ///
        /// Returns true only when this check confirms the physical-stop
        /// transition from Stopping to Idle.
        /// </summary>
        internal static bool ProgressFramingStop()
        {
            bool confirmed;

            lock (connectionLock)
            {
                if (framingHardwareState !=
                    FramingHardwareState.Stopping)
                {
                    return false;
                }

                CheckConnected(
                    "ProgressFramingStop");

                double currentRightAscension =
                    protocol.GetRightAscensionHours();

                double currentDeclination =
                    protocol.GetDeclinationDegrees();

                DateTime nowUtc =
                    DateTime.UtcNow;

                confirmed =
                    UpdateFramingStateFromCoordinates(
                        currentRightAscension,
                        currentDeclination,
                        nowUtc);
            }

            if (confirmed)
            {
                HardwareSupportStatusEvents.Raise();
            }

            return confirmed;
        }

        /// <summary>
        /// Move the telescope to its park position, stop all motion (or restrict to a small safe range), and set <see cref="AtPark" /> to True.
        /// </summary>
        internal static void Park()
        {
            LogMessage("Park", "Not implemented");
            throw new MethodNotImplementedException("Park");
        }

        /// <summary>
        /// Moves the scope in the given direction for the given interval or time at
        /// the rate given by the corresponding guide rate property
        /// </summary>
        /// <param name="Direction">The direction in which the guide-rate motion is to be made</param>
        /// <param name="Duration">The duration of the guide-rate motion (milliseconds)</param>
        internal static void PulseGuide(GuideDirections Direction, int Duration)
        {
            LogMessage("PulseGuide", "Not implemented");
            throw new MethodNotImplementedException("PulseGuide");
        }

        /// <summary>
        /// The right ascension (hours) of the telescope's current equatorial coordinates,
        /// in the coordinate system given by the EquatorialSystem property
        /// </summary>
        internal static double RightAscension
        {
            get
            {
                lock (connectionLock)
                {
                    CheckConnected("RightAscension Get");

                    double rightAscension =
                        protocol.GetRightAscensionHours();

                    LogMessage(
                        "RightAscension Get",
                        utilities.HoursToHMS(rightAscension));

                    return rightAscension;
                }
            }
        }

        /// <summary>
        /// The right ascension tracking rate offset from sidereal (seconds per sidereal second, default = 0.0)
        /// </summary>
        internal static double RightAscensionRate
        {
            get
            {
                double rightAscensionRate = 0.0;
                LogMessage("RightAscensionRate", "Get - " + rightAscensionRate.ToString());
                return rightAscensionRate;
            }
            set
            {
                LogMessage("RightAscensionRate Set", "Not implemented");
                throw new PropertyNotImplementedException("RightAscensionRate", true);
            }
        }

        /// <summary>
        /// Sets the telescope's park position to be its current position.
        /// </summary>
        internal static void SetPark()
        {
            LogMessage("SetPark", "Not implemented");
            throw new MethodNotImplementedException("SetPark");
        }

        /// <summary>
        /// Indicates the pointing state of the mount. Read the articles installed with the ASCOM Developer
        /// Components for more detailed information.
        /// </summary>
        internal static PierSide SideOfPier
        {
            get
            {
                LogMessage("SideOfPier Get", "Not implemented");
                throw new PropertyNotImplementedException("SideOfPier", false);
            }
            set
            {
                LogMessage("SideOfPier Set", "Not implemented");
                throw new PropertyNotImplementedException("SideOfPier", true);
            }
        }

        /// <summary>
        /// The local apparent sidereal time from the telescope's internal clock (hours, sidereal)
        /// </summary>
        internal static double SiderealTime
        {
            get
            {
                // 経度が未設定の場合は、
                // ASCOM.InvalidOperationExceptionをそのまま返す。
                double longitude = SiteLongitude;

                // このドライバの共通時刻源を使用する。
                DateTime utcDate = UTCDate;

                double siderealTime = 0.0;

                // NOVAS 3.1でグリニッジ視恒星時を計算する。
                using (var novas = new NOVAS31())
                {
                    double julianDate = utilities.DateUTCToJulian(utcDate);

                    novas.SiderealTime(
                        julianDate,
                        0,
                        novas.DeltaT(julianDate),
                        GstType.GreenwichApparentSiderealTime,
                        Method.EquinoxBased,
                        Accuracy.Full,
                        ref siderealTime);
                }

                // 経度を時間へ変換して地方恒星時に補正する。
                // 東経はプラス、西経はマイナス。
                siderealTime += longitude / 15.0;

                // 0時間以上24時間未満に整える。
                siderealTime = astroUtilities.ConditionRA(siderealTime);

                LogMessage(
                    "SiderealTime Get",
                    siderealTime.ToString("R", CultureInfo.InvariantCulture));

                return siderealTime;
            }
        }

        /// <summary>
        /// The elevation above mean sea level (meters) of the site at which the telescope is located
        /// </summary>
        internal static double SiteElevation
        {
            get
            {
                lock (siteLock)
                {
                    if (!siteElevation.HasValue)
                    {
                        LogMessage(
                            "SiteElevation Get",
                            "Site elevation has not been set.");

                        throw new ASCOM.InvalidOperationException(
                            "SiteElevation has not been set.");
                    }

                    double elevation = siteElevation.Value;

                    LogMessage(
                        "SiteElevation Get",
                        elevation.ToString("R", CultureInfo.InvariantCulture));

                    return elevation;
                }
            }

            set
            {
                if (double.IsNaN(value) ||
                    double.IsInfinity(value) ||
                    value < -300.0 ||
                    value > 10000.0)
                {
                    throw new InvalidValueException(
                        "SiteElevation",
                        value.ToString("R", CultureInfo.InvariantCulture),
                        "-300.0 to +10000.0 metres");
                }

                lock (siteLock)
                {
                    siteElevation = value;
                }

                LogMessage(
                    "SiteElevation Set",
                    value.ToString("R", CultureInfo.InvariantCulture));

                WriteProfile();
            }
        }

        /// <summary>
        /// The geodetic(map) latitude (degrees, positive North, WGS84) of the site at which the telescope is located.
        /// </summary>
        internal static double SiteLatitude
        {
            get
            {
                lock (siteLock)
                {
                    if (!siteLatitude.HasValue)
                    {
                        LogMessage(
                            "SiteLatitude Get",
                            "Site latitude has not been set.");

                        throw new ASCOM.InvalidOperationException(
                            "SiteLatitude has not been set.");
                    }

                    double latitude = siteLatitude.Value;

                    LogMessage(
                        "SiteLatitude Get",
                        latitude.ToString("R", CultureInfo.InvariantCulture));

                    return latitude;
                }
            }

            set
            {
                if (double.IsNaN(value) ||
                    double.IsInfinity(value) ||
                    value < -90.0 ||
                    value > 90.0)
                {
                    throw new InvalidValueException(
                        "SiteLatitude",
                        value.ToString("R", CultureInfo.InvariantCulture),
                        "-90.0 to +90.0 degrees");
                }

                lock (siteLock)
                {
                    siteLatitude = value;
                }

                LogMessage(
                    "SiteLatitude Set",
                    value.ToString("R", CultureInfo.InvariantCulture));

                WriteProfile();
            }
        }

        /// <summary>
        /// The longitude (degrees, positive East, WGS84) of the site at which the telescope is located.
        /// </summary>
        internal static double SiteLongitude
        {
            get
            {
                lock (siteLock)
                {
                    if (!siteLongitude.HasValue)
                    {
                        LogMessage(
                            "SiteLongitude Get",
                            "Site longitude has not been set.");

                        throw new ASCOM.InvalidOperationException(
                            "SiteLongitude has not been set.");
                    }

                    double longitude = siteLongitude.Value;

                    LogMessage(
                        "SiteLongitude Get",
                        longitude.ToString("R", CultureInfo.InvariantCulture));

                    return longitude;
                }
            }

            set
            {
                if (double.IsNaN(value) ||
                    double.IsInfinity(value) ||
                    value < -180.0 ||
                    value > 180.0)
                {
                    throw new InvalidValueException(
                        "SiteLongitude",
                        value.ToString("R", CultureInfo.InvariantCulture),
                        "-180.0 to +180.0 degrees");
                }

                lock (siteLock)
                {
                    siteLongitude = value;
                }

                LogMessage(
                    "SiteLongitude Set",
                    value.ToString("R", CultureInfo.InvariantCulture));

                WriteProfile();
            }
        }

        /// <summary>
        /// Specifies a post-slew settling time (sec.).
        /// </summary>
        internal static short SlewSettleTime
        {
            get
            {
                LogMessage("SlewSettleTime Get", "Not implemented");
                throw new PropertyNotImplementedException("SlewSettleTime", false);
            }
            set
            {
                LogMessage("SlewSettleTime Set", "Not implemented");
                throw new PropertyNotImplementedException("SlewSettleTime", true);
            }
        }

        /// <summary>
        /// Move the telescope to the given local horizontal coordinates, return when slew is complete
        /// </summary>
        internal static void SlewToAltAz(double Azimuth, double Altitude)
        {
            LogMessage("SlewToAltAz", "Not implemented");
            throw new MethodNotImplementedException("SlewToAltAz");
        }


        /// <summary>
        /// Move the telescope to the given local horizontal coordinates.
        /// This method must be implemented if CanSlewAltAzAsync returns true.
        /// It returns immediately after starting the slew.
        /// </summary>
        [System.Diagnostics.CodeAnalysis.SuppressMessage(
            "Style",
            "VSTHRD200:Use \"Async\" suffix for async methods",
            Justification = "internal static method name used for many years.")]
        internal static void SlewToAltAzAsync(
            double Azimuth,
            double Altitude)
        {
            LogMessage(
                "SlewToAltAzAsync",
                "Not implemented");

            throw new MethodNotImplementedException(
                "SlewToAltAzAsync");
        }

        /// <summary>
        /// Move the telescope to the given equatorial coordinates
        /// and return when the slew is complete.
        /// </summary>
        internal static void SlewToCoordinates(
            double RightAscension,
            double Declination)
        {
            bool slewStarted;
            bool raiseSupportStatusChanged = false;
            string changedGotoState = null;
            string incidentDetail = null;

            try
            {
                lock (connectionLock)
                {
                    SlewTrackingState previousSlewTrackingState =
                        slewTrackingState;

                    try
                    {
                        CheckConnected("SlewToCoordinates");

                // Keep the equatorial GOTO implementation inaccessible until
                // synchronous and asynchronous slewing, state monitoring and
                // hardware safety checks are ready to be enabled together.
                if (!CanSlew)
                {
                    LogMessage(
                        "SlewToCoordinates",
                        "Equatorial synchronous GOTO is currently disabled. " +
                        "No command was sent to the MTS-3.");

                    throw new MethodNotImplementedException(
                        "SlewToCoordinates");
                }

                        slewStarted =
                            StartEquatorialSlewToCoordinates(
                                RightAscension,
                                Declination,
                                "SlewToCoordinates",
                                ref incidentDetail);
                    }
                    finally
                    {
                        raiseSupportStatusChanged =
                            previousSlewTrackingState != slewTrackingState;

                        if (previousSlewTrackingState != slewTrackingState)
                        {
                            changedGotoState =
                                slewTrackingState.ToString();
                        }
                    }
                }
            }
            finally
            {
                if (incidentDetail != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseIncidentOccurred(
                            "GotoStartFailedOrUncertain",
                            incidentDetail);
                }

                if (changedGotoState != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseGotoStateChanged(
                            changedGotoState);
                }

                if (raiseSupportStatusChanged)
                {
                    HardwareSupportStatusEvents.Raise();
                }
            }

            // Do not hold connectionLock while waiting. This allows the STA
            // message loop to process AbortSlew, disconnect and status requests.
            if (slewStarted)
            {
                WaitForEquatorialSlewCompletion(
                    "SlewToCoordinates");
            }
        }

        /// <summary>
        /// Move the telescope to the given equatorial coordinates,
        /// returning immediately after starting the slew.
        /// </summary>
        [System.Diagnostics.CodeAnalysis.SuppressMessage(
            "Style",
            "VSTHRD200:Use \"Async\" suffix for async methods",
            Justification = "internal static method name used for many years.")]
        internal static void SlewToCoordinatesAsync(
            double RightAscension,
            double Declination)
        {
            bool raiseSupportStatusChanged = false;
            string changedGotoState = null;
            string incidentDetail = null;

            try
            {
                lock (connectionLock)
                {
                    SlewTrackingState previousSlewTrackingState =
                        slewTrackingState;

                    try
                    {
                        CheckConnected("SlewToCoordinatesAsync");

                // Keep the equatorial GOTO implementation inaccessible until
                // synchronous and asynchronous slewing, state monitoring and
                // hardware safety checks are ready to be enabled together.
                if (!CanSlewAsync)
                {
                    LogMessage(
                        "SlewToCoordinatesAsync",
                        "Equatorial asynchronous GOTO is currently disabled. " +
                        "No command was sent to the MTS-3.");

                    throw new MethodNotImplementedException(
                        "SlewToCoordinatesAsync");
                }

                        StartEquatorialSlewToCoordinates(
                            RightAscension,
                            Declination,
                            "SlewToCoordinatesAsync",
                            ref incidentDetail);
                    }
                    finally
                    {
                        raiseSupportStatusChanged =
                            previousSlewTrackingState != slewTrackingState;

                        if (previousSlewTrackingState != slewTrackingState)
                        {
                            changedGotoState =
                                slewTrackingState.ToString();
                        }
                    }
                }
            }
            finally
            {
                if (incidentDetail != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseIncidentOccurred(
                            "GotoStartFailedOrUncertain",
                            incidentDetail);
                }

                if (changedGotoState != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseGotoStateChanged(
                            changedGotoState);
                }

                if (raiseSupportStatusChanged)
                {
                    HardwareSupportStatusEvents.Raise();
                }
            }
        }

        /// <summary>
        /// Validates the requested equatorial coordinates, writes them to the
        /// MTS-3 and starts driver-side GOTO monitoring.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static bool StartEquatorialSlewToCoordinates(
            double rightAscension,
            double declination,
            string operationName,
            ref string incidentDetail)
        {
            // Validate both coordinates before writing either one
            // to the MTS-3.
            ValidateEquatorialSlewCoordinates(
                rightAscension,
                declination);

            if (framingHardwareState != FramingHardwareState.Idle)
            {
                throw new ASCOM.InvalidOperationException(
                    "GOTO cannot start while a Framing operation is in progress.");
            }

            if (slewTrackingState != SlewTrackingState.Idle ||
                moveAxisState != MoveAxisState.Idle)
            {
                throw new ASCOM.InvalidOperationException(
                    "A GOTO or MoveAxis operation is already in progress.");
            }

            LogMessage(
                operationName,
                $"Preparing equatorial GOTO. " +
                $"RA: {rightAscension.ToString("R", CultureInfo.InvariantCulture)} hours, " +
                $"Dec: {declination.ToString("R", CultureInfo.InvariantCulture)} degrees.");

            bool rightAscensionAccepted =
                protocol.SetTargetRightAscension(
                    rightAscension);

            if (!rightAscensionAccepted)
            {
                LogMessage(
                    operationName,
                    "MTS-3 rejected the target right ascension.");

                throw new ASCOM.InvalidOperationException(
                    "MTS-3 rejected the target right ascension.");
            }

            bool declinationAccepted =
                protocol.SetTargetDeclination(
                    declination);

            if (!declinationAccepted)
            {
                LogMessage(
                    operationName,
                    "MTS-3 rejected the target declination. " +
                    "The GOTO start command was not sent.");

                throw new ASCOM.InvalidOperationException(
                    "MTS-3 rejected the target declination.");
            }

            bool slewStarted =
                StartEquatorialSlewTracking(
                    rightAscension,
                    declination,
                    ref incidentDetail);

            if (slewStarted)
            {
                LogMessage(
                    operationName,
                    "The GOTO start command was accepted. " +
                    "Driver-side GOTO monitoring is active.");
            }
            else
            {
                LogMessage(
                    operationName,
                    "The target was already within the configured " +
                    "coordinate resolution. No GOTO movement was started.");
            }

            return slewStarted;
        }

        /// <summary>
        /// Waits until driver-side equatorial GOTO monitoring reports that
        /// movement has completed.
        ///
        /// connectionLock must not be held by the caller.
        /// </summary>
        private static void WaitForEquatorialSlewCompletion(
            string operationName)
        {
            LogMessage(
                operationName,
                "Waiting for the synchronous GOTO to complete.");

            while (true)
            {
                // Keep the STA Local Server message loop responsive while the
                // synchronous ASCOM method waits for the physical GOTO to finish.
                if (Application.MessageLoop)
                {
                    Application.DoEvents();
                }

                if (!Slewing)
                {
                    LogMessage(
                        operationName,
                        "The synchronous GOTO completed.");

                    return;
                }

                System.Threading.Thread.Sleep(
                    synchronousSlewPollingInterval);
            }
        }

        /// <summary>
        /// Move the telescope to the TargetRightAscension and
        /// TargetDeclination coordinates and return when the slew is complete.
        /// </summary>
        internal static void SlewToTarget()
        {
            bool slewStarted;
            bool raiseSupportStatusChanged = false;
            string changedGotoState = null;
            string incidentDetail = null;

            try
            {
                lock (connectionLock)
                {
                    SlewTrackingState previousSlewTrackingState =
                        slewTrackingState;

                    try
                    {
                        CheckConnected("SlewToTarget");

                // Keep the equatorial GOTO implementation inaccessible until
                // synchronous and asynchronous slewing, state monitoring and
                // hardware safety checks are ready to be enabled together.
                if (!CanSlew)
                {
                    LogMessage(
                        "SlewToTarget",
                        "Equatorial synchronous GOTO is currently disabled. " +
                        "No command was sent to the MTS-3.");

                    throw new MethodNotImplementedException(
                        "SlewToTarget");
                }

                if (slewTrackingState != SlewTrackingState.Idle)
                {
                    throw new ASCOM.InvalidOperationException(
                        "A GOTO operation is already in progress.");
                }

                if (framingHardwareState != FramingHardwareState.Idle)
                {
                    throw new ASCOM.InvalidOperationException(
                        "GOTO cannot start while a Framing operation is in progress.");
                }

                double targetRightAscension =
                    protocol.GetTargetRightAscensionHours();

                double targetDeclination =
                    protocol.GetTargetDeclinationDegrees();

                LogMessage(
                    "SlewToTarget",
                    $"Using the target coordinates stored in the MTS-3. " +
                    $"RA: {targetRightAscension.ToString("R", CultureInfo.InvariantCulture)} hours, " +
                    $"Dec: {targetDeclination.ToString("R", CultureInfo.InvariantCulture)} degrees.");

                        slewStarted =
                            StartEquatorialSlewToCoordinates(
                                targetRightAscension,
                                targetDeclination,
                                "SlewToTarget",
                                ref incidentDetail);
                    }
                    finally
                    {
                        raiseSupportStatusChanged =
                            previousSlewTrackingState != slewTrackingState;

                        if (previousSlewTrackingState != slewTrackingState)
                        {
                            changedGotoState =
                                slewTrackingState.ToString();
                        }
                    }
                }
            }
            finally
            {
                if (incidentDetail != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseIncidentOccurred(
                            "GotoStartFailedOrUncertain",
                            incidentDetail);
                }

                if (changedGotoState != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseGotoStateChanged(
                            changedGotoState);
                }

                if (raiseSupportStatusChanged)
                {
                    HardwareSupportStatusEvents.Raise();
                }
            }

            // Do not hold connectionLock while waiting. This allows the STA
            // message loop to process AbortSlew, disconnect and status requests.
            if (slewStarted)
            {
                WaitForEquatorialSlewCompletion(
                    "SlewToTarget");
            }
        }

        /// <summary>
        /// Move the telescope to the TargetRightAscension and
        /// TargetDeclination coordinates, returning immediately after
        /// starting the slew.
        /// </summary>
        [System.Diagnostics.CodeAnalysis.SuppressMessage(
            "Style",
            "VSTHRD200:Use \"Async\" suffix for async methods",
            Justification = "internal static method name used for many years.")]
        internal static void SlewToTargetAsync()
        {
            bool raiseSupportStatusChanged = false;
            string changedGotoState = null;
            string incidentDetail = null;

            try
            {
                lock (connectionLock)
                {
                    SlewTrackingState previousSlewTrackingState =
                        slewTrackingState;

                    try
                    {
                        CheckConnected("SlewToTargetAsync");

                // Keep the equatorial GOTO implementation inaccessible until
                // synchronous and asynchronous slewing, state monitoring and
                // hardware safety checks are ready to be enabled together.
                if (!CanSlewAsync)
                {
                    LogMessage(
                        "SlewToTargetAsync",
                        "Equatorial asynchronous GOTO is currently disabled. " +
                        "No command was sent to the MTS-3.");

                    throw new MethodNotImplementedException(
                        "SlewToTargetAsync");
                }

                if (slewTrackingState != SlewTrackingState.Idle)
                {
                    throw new ASCOM.InvalidOperationException(
                        "A GOTO operation is already in progress.");
                }

                if (framingHardwareState != FramingHardwareState.Idle)
                {
                    throw new ASCOM.InvalidOperationException(
                        "GOTO cannot start while a Framing operation is in progress.");
                }

                double targetRightAscension =
                    protocol.GetTargetRightAscensionHours();

                double targetDeclination =
                    protocol.GetTargetDeclinationDegrees();

                LogMessage(
                    "SlewToTargetAsync",
                    $"Using the target coordinates stored in the MTS-3. " +
                    $"RA: {targetRightAscension.ToString("R", CultureInfo.InvariantCulture)} hours, " +
                    $"Dec: {targetDeclination.ToString("R", CultureInfo.InvariantCulture)} degrees.");

                        StartEquatorialSlewToCoordinates(
                            targetRightAscension,
                            targetDeclination,
                            "SlewToTargetAsync",
                            ref incidentDetail);
                    }
                    finally
                    {
                        raiseSupportStatusChanged =
                            previousSlewTrackingState != slewTrackingState;

                        if (previousSlewTrackingState != slewTrackingState)
                        {
                            changedGotoState =
                                slewTrackingState.ToString();
                        }
                    }
                }
            }
            finally
            {
                if (incidentDetail != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseIncidentOccurred(
                            "GotoStartFailedOrUncertain",
                            incidentDetail);
                }

                if (changedGotoState != null)
                {
                    HardwareSupportDiagnosticEvents
                        .RaiseGotoStateChanged(
                            changedGotoState);
                }

                if (raiseSupportStatusChanged)
                {
                    HardwareSupportStatusEvents.Raise();
                }
            }
        }
        /// <summary>
        /// True if telescope is in the process of moving in response to one of the
        /// Slew methods or the <see cref="MoveAxis" /> method, False at all other times.
        /// </summary>
        internal static bool Slewing
        {
            get
            {
                bool raiseSupportStatusChanged = false;
                string changedGotoState = null;
                string changedMoveAxisState = null;

                try
                {
                    lock (connectionLock)
                    {
                        SlewTrackingState previousSlewTrackingState =
                            slewTrackingState;

                        MoveAxisState previousMoveAxisState =
                            moveAxisState;

                        try
                        {
                            CheckConnected("Slewing Get");

                            if (slewTrackingState == SlewTrackingState.Idle &&
                                moveAxisState == MoveAxisState.Idle)
                            {
                                LogMessage(
                                    "Slewing Get",
                                    "GOTO state: Idle, MoveAxis state: Idle, Slewing: False");

                                return false;
                            }

                            double currentRightAscension =
                                protocol.GetRightAscensionHours();

                            double currentDeclination =
                                protocol.GetDeclinationDegrees();

                            DateTime nowUtc =
                                DateTime.UtcNow;

                            bool gotoSlewing =
                                slewTrackingState != SlewTrackingState.Idle &&
                                UpdateSlewTrackingStateFromCoordinates(
                                    currentRightAscension,
                                    currentDeclination,
                                    nowUtc);

                            bool moveAxisSlewing =
                                moveAxisState != MoveAxisState.Idle &&
                                UpdateMoveAxisStateFromCoordinates(
                                    currentRightAscension,
                                    currentDeclination,
                                    nowUtc);

                            bool slewing =
                                gotoSlewing ||
                                moveAxisSlewing;

                            LogMessage(
                                "Slewing Get",
                                $"GOTO state: {slewTrackingState}, " +
                                $"MoveAxis state: {moveAxisState}, " +
                                $"Slewing: {slewing}, " +
                                $"RA: {currentRightAscension.ToString("R", CultureInfo.InvariantCulture)} hours, " +
                                $"Dec: {currentDeclination.ToString("R", CultureInfo.InvariantCulture)} degrees.");

                            return slewing;
                        }
                        finally
                        {
                            raiseSupportStatusChanged =
                                previousSlewTrackingState != slewTrackingState ||
                                previousMoveAxisState != moveAxisState;

                            if (previousSlewTrackingState != slewTrackingState)
                            {
                                changedGotoState =
                                    slewTrackingState.ToString();
                            }

                            if (previousMoveAxisState != moveAxisState)
                            {
                                changedMoveAxisState =
                                    moveAxisState.ToString();
                            }
                        }
                    }
                }
                finally
                {
                    if (changedGotoState != null)
                    {
                        HardwareSupportDiagnosticEvents
                            .RaiseGotoStateChanged(
                                changedGotoState);
                    }

                    if (changedMoveAxisState != null)
                    {
                        HardwareSupportDiagnosticEvents
                            .RaiseMoveAxisStateChanged(
                                changedMoveAxisState);
                    }

                    if (raiseSupportStatusChanged)
                    {
                        HardwareSupportStatusEvents.Raise();
                    }
                }
            }
        }

        /// <summary>
        /// Matches the scope's local horizontal coordinates to the given local horizontal coordinates.
        /// </summary>
        internal static void SyncToAltAz(double Azimuth, double Altitude)
        {
            LogMessage("SyncToAltAz", "Not implemented");
            throw new MethodNotImplementedException("SyncToAltAz");
        }

        /// <summary>
        /// Matches the scope's equatorial coordinates to the given equatorial coordinates.
        /// </summary>
        internal static void SyncToCoordinates(
            double RightAscension,
            double Declination)
        {
            lock (connectionLock)
            {
                CheckConnected("SyncToCoordinates");

                if (!CanSync)
                {
                    LogMessage(
                        "SyncToCoordinates",
                        "Equatorial coordinate sync is currently disabled. " +
                        "No command was sent to the MTS-3.");

                    throw new MethodNotImplementedException(
                        "SyncToCoordinates");
                }

                ValidateEquatorialSlewCoordinates(
                    RightAscension,
                    Declination);

                if (slewTrackingState != SlewTrackingState.Idle ||
                    moveAxisState != MoveAxisState.Idle)
                {
                    throw new ASCOM.InvalidOperationException(
                        "A coordinate sync cannot be performed while " +
                        "a GOTO or MoveAxis operation is in progress.");
                }

                LogMessage(
                    "SyncToCoordinates",
                    $"Preparing equatorial coordinate sync. " +
                    $"RA: {RightAscension.ToString("R", CultureInfo.InvariantCulture)} hours, " +
                    $"Dec: {Declination.ToString("R", CultureInfo.InvariantCulture)} degrees.");

                string response =
                    protocol.SyncToCoordinates(
                        RightAscension,
                        Declination);

                LogMessage(
                    "SyncToCoordinates",
                    $"MTS-3 coordinate sync response: {response}");
            }
        }

        /// <summary>
        /// Matches the scope's equatorial coordinates to the target equatorial coordinates.
        /// </summary>
        internal static void SyncToTarget()
        {
            lock (connectionLock)
            {
                CheckConnected("SyncToTarget");

                if (!CanSync)
                {
                    LogMessage(
                        "SyncToTarget",
                        "Equatorial target sync is currently disabled. " +
                        "No command was sent to the MTS-3.");

                    throw new MethodNotImplementedException(
                        "SyncToTarget");
                }

                if (slewTrackingState != SlewTrackingState.Idle ||
                    moveAxisState != MoveAxisState.Idle)
                {
                    throw new ASCOM.InvalidOperationException(
                        "A target coordinate sync cannot be performed while " +
                        "a GOTO or MoveAxis operation is in progress.");
                }

                double targetRightAscension =
                    protocol.GetTargetRightAscensionHours();

                double targetDeclination =
                    protocol.GetTargetDeclinationDegrees();

                ValidateEquatorialSlewCoordinates(
                    targetRightAscension,
                    targetDeclination);

                LogMessage(
                    "SyncToTarget",
                    $"Preparing target coordinate sync. " +
                    $"RA: {targetRightAscension.ToString("R", CultureInfo.InvariantCulture)} hours, " +
                    $"Dec: {targetDeclination.ToString("R", CultureInfo.InvariantCulture)} degrees.");

                string response =
                    protocol.SyncCoordinatesRaw();

                LogMessage(
                    "SyncToTarget",
                    $"MTS-3 coordinate sync response: {response}");
            }
        }

        /// <summary>
        /// The declination (degrees, positive North) for the target of an equatorial slew or sync operation
        /// </summary>
        internal static double TargetDeclination
        {
            get
            {
                lock (connectionLock)
                {
                    CheckConnected("TargetDeclination Get");

                    double targetDeclination =
                        protocol.GetTargetDeclinationDegrees();

                    LogMessage(
                        "TargetDeclination Get",
                        utilities.DegreesToDMS(
                            targetDeclination,
                            ":",
                            ":",
                            ""));

                    return targetDeclination;
                }
            }

            set
            {
                lock (connectionLock)
                {
                    CheckConnected("TargetDeclination Set");

                    if (double.IsNaN(value) ||
                        double.IsInfinity(value) ||
                        value < -90.0 ||
                        value > 90.0)
                    {
                        string invalidValue =
                            value.ToString(
                                "R",
                                CultureInfo.InvariantCulture);

                        LogMessage(
                            "TargetDeclination Set",
                            $"Invalid value: {invalidValue}");

                        throw new InvalidValueException(
                            "TargetDeclination",
                            invalidValue,
                            "-90.0 to +90.0 degrees");
                    }

                    LogMessage(
                        "TargetDeclination Set",
                        $"Sending target declination: " +
                        $"{value.ToString("R", CultureInfo.InvariantCulture)} degrees");

                    bool accepted =
                        protocol.SetTargetDeclination(value);

                    if (!accepted)
                    {
                        LogMessage(
                            "TargetDeclination Set",
                            "MTS-3 rejected the target declination.");

                        throw new ASCOM.InvalidOperationException(
                            "MTS-3 rejected the target declination.");
                    }

                    LogMessage(
                        "TargetDeclination Set",
                        $"Target declination accepted: " +
                        $"{utilities.DegreesToDMS(value, ":", ":", "")}");
                }
            }
        }

        /// <summary>
        /// The right ascension (hours) for the target of an equatorial slew or sync operation
        /// </summary>
        internal static double TargetRightAscension
        {
            get
            {
                lock (connectionLock)
                {
                    CheckConnected("TargetRightAscension Get");

                    double targetRightAscension =
                        protocol.GetTargetRightAscensionHours();

                    LogMessage(
                        "TargetRightAscension Get",
                        utilities.HoursToHMS(targetRightAscension));

                    return targetRightAscension;
                }
            }

            set
            {
                lock (connectionLock)
                {
                    CheckConnected("TargetRightAscension Set");

                    if (double.IsNaN(value) ||
                        double.IsInfinity(value) ||
                        value < 0.0 ||
                        value >= 24.0)
                    {
                        string invalidValue =
                            value.ToString(
                                "R",
                                CultureInfo.InvariantCulture);

                        LogMessage(
                            "TargetRightAscension Set",
                            $"Invalid value: {invalidValue}");

                        throw new InvalidValueException(
                            "TargetRightAscension",
                            invalidValue,
                            "0.0 or greater and less than 24.0 hours");
                    }

                    LogMessage(
                        "TargetRightAscension Set",
                        $"Sending target right ascension: " +
                        $"{value.ToString("R", CultureInfo.InvariantCulture)} hours");

                    bool accepted =
                        protocol.SetTargetRightAscension(value);

                    if (!accepted)
                    {
                        LogMessage(
                            "TargetRightAscension Set",
                            "MTS-3 rejected the target right ascension.");

                        throw new ASCOM.InvalidOperationException(
                            "MTS-3 rejected the target right ascension.");
                    }

                    LogMessage(
                        "TargetRightAscension Set",
                        $"Target right ascension accepted: " +
                        $"{utilities.HoursToHMS(value)}");
                }
            }
        }

        /// <summary>
        /// The state of the telescope's sidereal tracking drive.
        /// </summary>
        internal static bool Tracking
        {
            get
            {
                bool tracking = true;
                LogMessage("Tracking", "Get - " + tracking.ToString());
                return tracking;
            }
            set
            {
                LogMessage("Tracking Set", "Not implemented");
                throw new PropertyNotImplementedException("Tracking", true);
            }
        }

        /// <summary>
        /// The current tracking rate of the telescope's sidereal drive
        /// </summary>
        internal static DriveRates TrackingRate
        {
            get
            {
                const DriveRates DEFAULT_DRIVERATE = DriveRates.driveSidereal;
                LogMessage("TrackingRate Get", $"{DEFAULT_DRIVERATE}");
                return DEFAULT_DRIVERATE;
            }
            set
            {
                LogMessage("TrackingRate Set", "Not implemented");
                throw new PropertyNotImplementedException("TrackingRate", true);
            }
        }

        /// <summary>
        /// Returns a collection of supported <see cref="DriveRates" /> values that describe the permissible
        /// values of the <see cref="TrackingRate" /> property for this telescope type.
        /// </summary>
        internal static ITrackingRates TrackingRates
        {
            get
            {
                ITrackingRates trackingRates = new TrackingRates();
                LogMessage("TrackingRates", "Get - ");
                foreach (DriveRates driveRate in trackingRates)
                {
                    LogMessage("TrackingRates", "Get - " + driveRate.ToString());
                }
                return trackingRates;
            }
        }

        /// <summary>
        /// The UTC date/time of the telescope's internal clock
        /// </summary>
        internal static DateTime UTCDate
        {
            get
            {
                // MTS-3本体の時計は使用せず、ホストPCのUTC時計を
                // このドライバの時刻源として使用する。
                DateTime utcDate = DateTime.UtcNow;

                LogMessage(
                    "UTCDate Get",
                    utcDate.ToString("O", CultureInfo.InvariantCulture));

                return utcDate;
            }

            set
            {
                // このドライバはMTS-3本体へ時刻を書き込まない。
                LogMessage(
                    "UTCDate Set",
                    "Not implemented. The driver uses the host PC UTC clock.");

                throw new PropertyNotImplementedException("UTCDate", true);
            }
        }

        /// <summary>
        /// Takes telescope out of the Parked state.
        /// </summary>
        internal static void Unpark()
        {
            LogMessage("Unpark", "Not implemented");
            throw new MethodNotImplementedException("Unpark");
        }

        #endregion

        /// <summary>
        /// Validates equatorial coordinates before any target coordinate
        /// is written to the MTS-3.
        ///
        /// This method does not communicate with the telescope.
        /// </summary>
        private static void ValidateEquatorialSlewCoordinates(
            double rightAscension,
            double declination)
        {
            if (double.IsNaN(rightAscension) ||
                double.IsInfinity(rightAscension) ||
                rightAscension < 0.0 ||
                rightAscension >= 24.0)
            {
                string invalidValue =
                    rightAscension.ToString(
                        "R",
                        CultureInfo.InvariantCulture);

                LogMessage(
                    "ValidateEquatorialSlewCoordinates",
                    $"Invalid right ascension: {invalidValue}");

                throw new InvalidValueException(
                    "RightAscension",
                    invalidValue,
                    "0.0 or greater and less than 24.0 hours");
            }

            if (double.IsNaN(declination) ||
                double.IsInfinity(declination) ||
                declination < -90.0 ||
                declination > 90.0)
            {
                string invalidValue =
                    declination.ToString(
                        "R",
                        CultureInfo.InvariantCulture);

                LogMessage(
                    "ValidateEquatorialSlewCoordinates",
                    $"Invalid declination: {invalidValue}");

                throw new InvalidValueException(
                    "Declination",
                    invalidValue,
                    "-90.0 to +90.0 degrees");
            }
        }

        /// <summary>
        /// Sends the LX200 GOTO start command and starts driver-side
        /// monitoring when the target is sufficiently different from
        /// the current telescope position.
        ///
        /// Target coordinates must already have been written to the MTS-3.
        ///
        /// Returns true when :MS# was sent and accepted.
        /// Returns false when the target is already within the configured
        /// coordinate resolution and no GOTO is required.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static bool StartEquatorialSlewTracking(
            double targetRightAscension,
            double targetDeclination,
            ref string incidentDetail)
        {
            if (slewTrackingState != SlewTrackingState.Idle ||
                moveAxisState != MoveAxisState.Idle)
            {
                throw new ASCOM.InvalidOperationException(
                    "A GOTO or MoveAxis operation is already in progress.");
            }

            ResetSlewTrackingState();

            try
            {
                // Capture the telescope position before deciding whether
                // a physical GOTO movement is required.
                CaptureSlewTrackingBaseline();

                bool slewRequired =
                    !SlewTargetMatch.IsMatch(
                        previousSlewRightAscension,
                        previousSlewDeclination,
                        targetRightAscension,
                        targetDeclination);

                if (!slewRequired)
                {
                    LogMessage(
                        "StartEquatorialSlewTracking",
                        "The target coordinates match the current telescope coordinates " +
                        "at the LX200 command resolution. " +
                        "No GOTO start command was sent.");

                    ResetSlewTrackingState();

                    return false;
                }

                slewTargetRightAscension =
                    targetRightAscension;

                slewTargetDeclination =
                    targetDeclination;

                LogMessage(
                    "StartEquatorialSlewTracking",
                    $"Stored GOTO target coordinates. " +
                    $"RA: {slewTargetRightAscension.ToString("R", CultureInfo.InvariantCulture)} hours, " +
                    $"Dec: {slewTargetDeclination.ToString("R", CultureInfo.InvariantCulture)} degrees.");

                SlewStartResult result;

                try
                {
                    result =
                        protocol.StartSlew();
                }
                catch
                {
                    slewTrackingState =
                        SlewTrackingState.Starting;

                    DateTime stopRequestedUtc =
                        DateTime.UtcNow;

                    try
                    {
                        protocol.StopAllMotion();

                        incidentDetail =
                            "SafetyStopCommandSent";

                        slewTrackingState =
                            SlewTrackingState.Stopping;

                        slewStoppingStartedUtc =
                            stopRequestedUtc;

                        lastSlewMotionUtc =
                            stopRequestedUtc;

                        try
                        {
                            LogMessage(
                                "StartEquatorialSlewTracking",
                                "Stop-all-motion command sent after the GOTO start " +
                                "command failed or its completion was uncertain.");
                        }
                        catch
                        {
                        }
                    }
                    catch (Exception stopException)
                    {
                        incidentDetail =
                            "SafetyStopCommandFailed";

                        try
                        {
                            LogMessage(
                                "StartEquatorialSlewTracking",
                                "The safety stop command also failed after the GOTO " +
                                "start command failed or its completion was uncertain. " +
                                $"Physical motion may be unknown: {stopException}");
                        }
                        catch
                        {
                        }
                    }

                    throw;
                }

                switch (result)
                {
                    case SlewStartResult.Started:
                        slewStartedUtc =
                            DateTime.UtcNow;

                        slewTrackingState =
                            SlewTrackingState.Starting;

                        LogMessage(
                            "StartEquatorialSlewTracking",
                            "MTS-3 accepted the GOTO start command. " +
                            "Driver-side GOTO state changed to Starting.");

                        return true;

                    case SlewStartResult.BelowHorizon:
                        throw new ASCOM.InvalidOperationException(
                            "MTS-3 rejected the GOTO because the target " +
                            "is below the horizon.");

                    case SlewStartResult.AboveElevationLimit:
                        throw new ASCOM.InvalidOperationException(
                            "MTS-3 rejected the GOTO because the target " +
                            "is above the elevation limit.");

                    default:
                        throw new ASCOM.InvalidOperationException(
                            $"MTS-3 returned an unsupported GOTO start result: {result}.");
                }
            }
            catch
            {
                if (slewTrackingState == SlewTrackingState.Idle)
                {
                    ResetSlewTrackingState();
                }

                throw;
            }
        }

        /// <summary>
        /// Updates the driver-side GOTO monitoring state from the latest
        /// telescope coordinates.
        ///
        /// This method normally updates driver-side state without communicating
        /// with the telescope. If movement does not start within the allowed time,
        /// it sends the stop-all-motion command as a safety action.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static bool UpdateSlewTrackingStateFromCoordinates(
            double currentRightAscension,
            double currentDeclination,
            DateTime nowUtc)
        {
            if (slewTrackingState == SlewTrackingState.Idle)
            {
                return false;
            }

            if (!hasPreviousSlewCoordinates)
            {
                StoreSlewCoordinates(
                    currentRightAscension,
                    currentDeclination);

                if (slewStartedUtc == DateTime.MinValue)
                {
                    slewStartedUtc = nowUtc;
                }

                if (lastSlewMotionUtc == DateTime.MinValue)
                {
                    lastSlewMotionUtc = nowUtc;
                }

                LogMessage(
                    "UpdateSlewTrackingStateFromCoordinates",
                    "No previous GOTO coordinates were available. " +
                    "The current coordinates were stored as the comparison baseline.");

                return true;
            }

            bool positionChanged =
                HasSlewPositionChanged(
                    currentRightAscension,
                    currentDeclination,
                    slewRightAscensionResolutionArcseconds,
                    slewDeclinationResolutionArcseconds);

            if (slewTrackingState == SlewTrackingState.Stopping)
            {
                if (positionChanged)
                {
                    lastSlewMotionUtc =
                        nowUtc;

                    StoreSlewCoordinates(
                        currentRightAscension,
                        currentDeclination);

                    if (HasSlewStoppingTimedOut(nowUtc))
                    {
                        LogMessage(
                            "UpdateSlewTrackingStateFromCoordinates",
                            "Coordinate movement is still detected after the stop-all-motion timeout. " +
                            "GOTO state remains Stopping.");

                        throw new ASCOM.InvalidOperationException(
                            "The telescope is still moving after the stop-all-motion timeout. " +
                            "The driver will keep the GOTO state as Stopping.");
                    }

                    LogMessage(
                        "UpdateSlewTrackingStateFromCoordinates",
                        "Coordinate movement is still detected after the stop-all-motion command. " +
                        "GOTO state remains Stopping.");

                    return true;
                }

                if (lastSlewMotionUtc == DateTime.MinValue)
                {
                    lastSlewMotionUtc =
                        nowUtc;
                }

                TimeSpan timeSinceLastMotion =
                    nowUtc - lastSlewMotionUtc;

                if (global::MTS3.Core.Safety.SlewSettleTime.HasElapsed(
                        lastSlewMotionUtc,
                        nowUtc,
                        slewSettleTime))
                {
                    LogMessage(
                        "UpdateSlewTrackingStateFromCoordinates",
                        $"No coordinate change above the configured resolution " +
                        $"was detected for {timeSinceLastMotion.TotalSeconds:F1} seconds " +
                        "after the stop-all-motion command. GOTO state changed from Stopping to Idle.");

                    ResetSlewTrackingState();

                    return false;
                }

                return true;
            }

            if (positionChanged)
            {
                if (slewTrackingState != SlewTrackingState.Moving)
                {
                    LogMessage(
                        "UpdateSlewTrackingStateFromCoordinates",
                        $"GOTO state changed from {slewTrackingState} to Moving.");
                }

                slewTrackingState =
                    SlewTrackingState.Moving;

                lastSlewMotionUtc = nowUtc;

                StoreSlewCoordinates(
                    currentRightAscension,
                    currentDeclination);

                return true;
            }

            // Starting must not be interpreted as complete merely because
            // movement has not yet been detected.
            if (slewTrackingState == SlewTrackingState.Starting)
            {
                if (slewStartedUtc == DateTime.MinValue)
                {
                    slewStartedUtc = nowUtc;
                }

                TimeSpan timeSinceSlewStarted =
                    nowUtc - slewStartedUtc;

                if (SlewStartTimeout.HasTimedOut(
                        slewStartedUtc,
                        nowUtc,
                        slewStartTimeout))
                {
                    LogMessage(
                        "UpdateSlewTrackingStateFromCoordinates",
                        $"MTS-3 accepted the GOTO start command, but no coordinate " +
                        $"change above the configured resolution was detected within " +
                        $"{timeSinceSlewStarted.TotalSeconds:F1} seconds. " +
                        "Sending the stop-all-motion command as a safety action.");

                    protocol.StopAllMotion();

                    slewTrackingState =
                        SlewTrackingState.Stopping;

                    slewStoppingStartedUtc =
                        nowUtc;

                    lastSlewMotionUtc =
                        nowUtc;

                    LogMessage(
                        "UpdateSlewTrackingStateFromCoordinates",
                        "Stop-all-motion command sent after the GOTO start timeout.");

                    throw new ASCOM.InvalidOperationException(
                        "MTS-3 accepted the GOTO start command, but the telescope " +
                        "did not begin moving within the allowed time. " +
                        "A stop-all-motion command was sent.");
                }

                return true;
            }

            if (slewTrackingState == SlewTrackingState.Moving)
            {
                slewTrackingState =
                    SlewTrackingState.Settling;

                LogMessage(
                    "UpdateSlewTrackingStateFromCoordinates",
                    "No coordinate change above the configured resolution " +
                    "was detected. GOTO state changed from Moving to Settling.");
            }

            if (slewTrackingState == SlewTrackingState.Settling)
            {
                if (lastSlewMotionUtc == DateTime.MinValue)
                {
                    lastSlewMotionUtc = nowUtc;
                }

                TimeSpan timeSinceLastMotion =
                    nowUtc - lastSlewMotionUtc;

                if (global::MTS3.Core.Safety.SlewSettleTime.HasElapsed(
                        lastSlewMotionUtc,
                        nowUtc,
                        slewSettleTime))
                {
                    bool targetReached =
                        IsSlewTargetReached(
                            currentRightAscension,
                            currentDeclination);

                    if (targetReached)
                    {
                        LogMessage(
                            "UpdateSlewTrackingStateFromCoordinates",
                            $"No coordinate change above the configured resolution " +
                            $"was detected for {timeSinceLastMotion.TotalSeconds:F1} seconds, " +
                            "and the current coordinates are within the configured " +
                            "GOTO completion tolerances. " +
                            "GOTO state changed from Settling to Idle.");

                        ResetSlewTrackingState();

                        return false;
                    }

                    if (global::MTS3.Core.Safety.SlewTargetMismatchTimeout.HasTimedOut(
                            lastSlewMotionUtc,
                            nowUtc,
                            slewTargetMismatchTimeout))
                    {
                        LogMessage(
                            "UpdateSlewTrackingStateFromCoordinates",
                            $"No coordinate change above the configured resolution " +
                            $"was detected for {timeSinceLastMotion.TotalSeconds:F1} seconds, " +
                            "but the current coordinates do not match the stored GOTO target. " +
                            "Sending the stop-all-motion command as a safety action.");

                        protocol.StopAllMotion();

                        slewTrackingState =
                            SlewTrackingState.Stopping;

                        slewStoppingStartedUtc =
                            nowUtc;

                        lastSlewMotionUtc =
                            nowUtc;

                        LogMessage(
                            "UpdateSlewTrackingStateFromCoordinates",
                            "Stop-all-motion command sent after the GOTO target mismatch timeout.");

                        throw new ASCOM.InvalidOperationException(
                            "The telescope stopped moving before reaching the requested " +
                            "GOTO target. A stop-all-motion command was sent.");
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Captures the telescope coordinates immediately before a GOTO starts
        /// and initializes the driver-side GOTO monitoring timestamps.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static void CaptureSlewTrackingBaseline()
        {
            double currentRightAscension =
                protocol.GetRightAscensionHours();

            double currentDeclination =
                protocol.GetDeclinationDegrees();

            StoreSlewCoordinates(
                currentRightAscension,
                currentDeclination);

            DateTime nowUtc = DateTime.UtcNow;

            slewStartedUtc = nowUtc;
            lastSlewMotionUtc = nowUtc;

            LogMessage(
                "CaptureSlewTrackingBaseline",
                $"Stored baseline coordinates. " +
                $"RA: {currentRightAscension.ToString("R", CultureInfo.InvariantCulture)} hours, " +
                $"Dec: {currentDeclination.ToString("R", CultureInfo.InvariantCulture)} degrees.");
        }

        /// <summary>
        /// Stores the current telescope coordinates for the next GOTO
        /// movement comparison.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static void StoreSlewCoordinates(
            double currentRightAscension,
            double currentDeclination)
        {
            previousSlewRightAscension =
                currentRightAscension;

            previousSlewDeclination =
                currentDeclination;

            hasPreviousSlewCoordinates = true;
        }

        /// <summary>
        /// Determines whether the current telescope coordinates are within
        /// the configured GOTO completion tolerances of the stored target.
        ///
        /// This method does not communicate with the telescope.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static bool IsSlewTargetReached(
            double currentRightAscension,
            double currentDeclination)
        {
            return SlewTargetMatch.IsWithinTolerance(
                currentRightAscension,
                currentDeclination,
                slewTargetRightAscension,
                slewTargetDeclination,
                slewCompletionRightAscensionToleranceSecondsOfTime,
                slewCompletionDeclinationToleranceArcseconds);
        }

        /// <summary>
        /// Determines whether the telescope coordinates have changed by at least
        /// the configured RA or Declination resolution.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static bool HasSlewPositionChanged(
            double currentRightAscension,
            double currentDeclination,
            double rightAscensionResolutionArcseconds,
            double declinationResolutionArcseconds)
        {
            if (!hasPreviousSlewCoordinates)
            {
                return false;
            }

            return SlewPositionChange.HasChanged(
                currentRightAscension,
                currentDeclination,
                previousSlewRightAscension,
                previousSlewDeclination,
                rightAscensionResolutionArcseconds,
                declinationResolutionArcseconds);
        }

        /// <summary>
        /// Updates the driver-side MoveAxis monitoring state from the
        /// latest telescope coordinates.
        ///
        /// Active MoveAxis states remain active until a stop request changes
        /// the state to PrimaryStopping or SecondaryStopping. A stopping state
        /// returns to Idle only after coordinate movement has ceased for the
        /// configured settle time.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static bool UpdateMoveAxisStateFromCoordinates(
            double currentRightAscension,
            double currentDeclination,
            DateTime nowUtc)
        {
            if (moveAxisState == MoveAxisState.Idle)
            {
                return false;
            }

            bool stopping =
                moveAxisState == MoveAxisState.PrimaryStopping ||
                moveAxisState == MoveAxisState.SecondaryStopping;

            if (!hasPreviousMoveAxisCoordinates)
            {
                StoreMoveAxisCoordinates(
                    currentRightAscension,
                    currentDeclination);

                if (moveAxisStartedUtc == DateTime.MinValue)
                {
                    moveAxisStartedUtc =
                        nowUtc;
                }

                lastMoveAxisMotionUtc =
                    nowUtc;

                if (stopping &&
                    moveAxisStoppingStartedUtc == DateTime.MinValue)
                {
                    moveAxisStoppingStartedUtc =
                        nowUtc;
                }

                LogMessage(
                    "UpdateMoveAxisStateFromCoordinates",
                    "No previous MoveAxis coordinates were available. " +
                    "The current coordinates were stored as the comparison baseline.");

                return true;
            }

            bool positionChanged =
                HasMoveAxisPositionChanged(
                    currentRightAscension,
                    currentDeclination);

            if (!stopping)
            {
                if (positionChanged)
                {
                    hasMoveAxisMotionStarted =
                        true;

                    lastMoveAxisMotionUtc =
                        nowUtc;

                    StoreMoveAxisCoordinates(
                        currentRightAscension,
                        currentDeclination);

                    return true;
                }

                if (!hasMoveAxisMotionStarted)
                {
                    if (moveAxisStartedUtc == DateTime.MinValue)
                    {
                        moveAxisStartedUtc =
                            nowUtc;
                    }

                    TimeSpan timeSinceMoveAxisStarted =
                        nowUtc - moveAxisStartedUtc;

                    if (HasMoveAxisStartTimedOut(nowUtc))
                    {
                        LogMessage(
                            "UpdateMoveAxisStateFromCoordinates",
                            $"MoveAxis start commands were sent, but no coordinate " +
                            $"change above the configured resolution was detected " +
                            $"within {timeSinceMoveAxisStarted.TotalSeconds:F1} seconds. " +
                            "Sending the stop-all-motion command as a safety action.");

                        protocol.StopAllMotion();

                        ChangeMoveAxisStateToStopping(
                            nowUtc);

                        LogMessage(
                            "UpdateMoveAxisStateFromCoordinates",
                            "Stop-all-motion command sent after the " +
                            "MoveAxis start timeout.");

                        throw new ASCOM.InvalidOperationException(
                            "The MoveAxis commands were sent to the MTS-3, " +
                            "but coordinate movement was not detected within " +
                            "the allowed time. A stop-all-motion command was sent.");
                    }
                }

                return true;
            }

            if (moveAxisStoppingStartedUtc == DateTime.MinValue)
            {
                moveAxisStoppingStartedUtc =
                    nowUtc;
            }

            if (positionChanged)
            {
                lastMoveAxisMotionUtc =
                    nowUtc;

                StoreMoveAxisCoordinates(
                    currentRightAscension,
                    currentDeclination);

                if (HasMoveAxisStoppingTimedOut(nowUtc))
                {
                    LogMessage(
                        "UpdateMoveAxisStateFromCoordinates",
                        "Coordinate movement is still detected after the " +
                        "MoveAxis stop timeout. MoveAxis state remains Stopping.");

                    throw new ASCOM.InvalidOperationException(
                        "The telescope is still moving after the MoveAxis " +
                        "stop timeout. The driver will keep the MoveAxis " +
                        "state as Stopping.");
                }

                LogMessage(
                    "UpdateMoveAxisStateFromCoordinates",
                    "Coordinate movement is still detected after the " +
                    "MoveAxis stop command. MoveAxis state remains Stopping.");

                return true;
            }

            if (lastMoveAxisMotionUtc == DateTime.MinValue)
            {
                lastMoveAxisMotionUtc =
                    nowUtc;
            }

            TimeSpan timeSinceLastMotion =
                nowUtc - lastMoveAxisMotionUtc;

            if (global::MTS3.Core.Safety.SlewSettleTime.HasElapsed(
                    lastMoveAxisMotionUtc,
                    nowUtc,
                    slewSettleTime))
            {
                LogMessage(
                    "UpdateMoveAxisStateFromCoordinates",
                    $"No coordinate change above the configured resolution " +
                    $"was detected for {timeSinceLastMotion.TotalSeconds:F1} seconds " +
                    "after the MoveAxis stop command. " +
                    "MoveAxis state changed from Stopping to Idle.");

                ResetMoveAxisState();

                return false;
            }

            return true;
        }

        /// <summary>
        /// Stores the current telescope coordinates for the next MoveAxis
        /// movement comparison.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static void StoreMoveAxisCoordinates(
            double currentRightAscension,
            double currentDeclination)
        {
            previousMoveAxisRightAscension =
                currentRightAscension;

            previousMoveAxisDeclination =
                currentDeclination;

            hasPreviousMoveAxisCoordinates =
                true;
        }

        /// <summary>
        /// Determines whether the telescope coordinates have changed by at
        /// least the configured coordinate-response resolution while MoveAxis
        /// is active.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static bool HasMoveAxisPositionChanged(
            double currentRightAscension,
            double currentDeclination)
        {
            if (!hasPreviousMoveAxisCoordinates)
            {
                return false;
            }

            return SlewPositionChange.HasChanged(
                currentRightAscension,
                currentDeclination,
                previousMoveAxisRightAscension,
                previousMoveAxisDeclination,
                slewRightAscensionResolutionArcseconds,
                slewDeclinationResolutionArcseconds);
        }

        /// <summary>
        /// Advances Framing stop monitoring from the latest telescope
        /// coordinates.
        ///
        /// Returns true only when this call positively confirms the
        /// Stopping-to-Idle physical-stop transition. Idle or any
        /// incomplete stopping observation returns false.
        ///
        /// This method does not communicate with the telescope.
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static bool UpdateFramingStateFromCoordinates(
            double currentRightAscension,
            double currentDeclination,
            DateTime nowUtc)
        {
            if (framingHardwareState !=
                FramingHardwareState.Stopping)
            {
                return false;
            }

            if (!hasPreviousFramingCoordinates)
            {
                StoreFramingCoordinates(
                    currentRightAscension,
                    currentDeclination);

                lastFramingMotionUtc =
                    nowUtc;

                return false;
            }

            bool positionChanged =
                HasFramingPositionChanged(
                    currentRightAscension,
                    currentDeclination);

            if (positionChanged)
            {
                StoreFramingCoordinates(
                    currentRightAscension,
                    currentDeclination);

                lastFramingMotionUtc =
                    nowUtc;

                return false;
            }

            if (lastFramingMotionUtc ==
                DateTime.MinValue)
            {
                lastFramingMotionUtc =
                    nowUtc;

                return false;
            }

            if (!global::MTS3.Core.Safety.SlewSettleTime.HasElapsed(
                    lastFramingMotionUtc,
                    nowUtc,
                    slewSettleTime))
            {
                return false;
            }

            ResetFramingStopMonitoringState();

            framingHardwareState =
                FramingHardwareState.Idle;

            return true;
        }

        /// <summary>
        /// Stores the latest Framing stop-monitoring coordinates.
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static void StoreFramingCoordinates(
            double currentRightAscension,
            double currentDeclination)
        {
            previousFramingRightAscension =
                currentRightAscension;

            previousFramingDeclination =
                currentDeclination;

            hasPreviousFramingCoordinates =
                true;
        }

        /// <summary>
        /// Determines whether Framing stop-monitoring coordinates changed
        /// by at least the configured coordinate-response resolution.
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static bool HasFramingPositionChanged(
            double currentRightAscension,
            double currentDeclination)
        {
            if (!hasPreviousFramingCoordinates)
            {
                return false;
            }

            return SlewPositionChange.HasChanged(
                currentRightAscension,
                currentDeclination,
                previousFramingRightAscension,
                previousFramingDeclination,
                slewRightAscensionResolutionArcseconds,
                slewDeclinationResolutionArcseconds);
        }

        /// <summary>
        /// Clears only the Framing physical-stop monitoring data.
        /// It does not change FramingHardwareState.
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static void ResetFramingStopMonitoringState()
        {
            hasPreviousFramingCoordinates =
                false;

            previousFramingRightAscension =
                0.0;

            previousFramingDeclination =
                0.0;

            lastFramingMotionUtc =
                DateTime.MinValue;
        }

        #region Private properties and methods
        /// <summary>
        /// Clears all driver-side GOTO monitoring state.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static void ResetSlewTrackingState()
        {
            slewTrackingState = SlewTrackingState.Idle;

            hasPreviousSlewCoordinates = false;

            previousSlewRightAscension = 0.0;
            previousSlewDeclination = 0.0;

            slewTargetRightAscension = 0.0;
            slewTargetDeclination = 0.0;

            slewStartedUtc = DateTime.MinValue;
            lastSlewMotionUtc = DateTime.MinValue;
            slewStoppingStartedUtc = DateTime.MinValue;
        }

        /// <summary>
        /// Clears all driver-side MoveAxis state.
        ///
        /// connectionLock must already be held by the caller.
        /// </summary>
        private static void ResetMoveAxisState()
        {
            moveAxisState = MoveAxisState.Idle;

            moveAxisOwnerUniqueId = null;

            hasPreviousMoveAxisCoordinates = false;

            previousMoveAxisRightAscension = 0.0;
            previousMoveAxisDeclination = 0.0;

            moveAxisStartedUtc = DateTime.MinValue;
            hasMoveAxisMotionStarted = false;

            lastMoveAxisMotionUtc = DateTime.MinValue;
            moveAxisStoppingStartedUtc = DateTime.MinValue;
        }

        // Useful methods that can be used as required to help with driver development

        /// <summary>
        /// Returns true if there is a valid connection to the driver hardware
        /// </summary>
        private static bool IsConnected
        {
            get
            {
                lock (connectionLock)
                {
                    return connectedState
                        && protocol != null
                        && protocol.IsConnected;
                }
            }
        }

        /// <summary>
        /// Use this function to throw an exception if we aren't connected to the hardware
        /// </summary>
        /// <param name="message"></param>
        private static void CheckConnected(string message)
        {
            if (!IsConnected)
            {
                throw new NotConnectedException(message);
            }
        }

        private static void ApplyLoggingLevel(
            MTS3.Core.LoggingProtocol.LoggingLevel level)
        {
            switch (level)
            {
                case MTS3.Core.LoggingProtocol.LoggingLevel.Troubleshooting:
                case MTS3.Core.LoggingProtocol.LoggingLevel.Detailed:
                    loggingLevel = level;
                    tl.Enabled = true;
                    return;

                case MTS3.Core.LoggingProtocol.LoggingLevel.Off:
                default:
                    loggingLevel =
                        MTS3.Core.LoggingProtocol.LoggingLevel.Off;
                    tl.Enabled = false;
                    return;
            }
        }

        internal static MTS3.Core.LoggingProtocol.LoggingLevel SetLoggingLevel(
            MTS3.Core.LoggingProtocol.LoggingLevel level)
        {
            ApplyLoggingLevel(
                level);

            try
            {
                WriteLoggingLevelProfile();
            }
            catch (Exception)
            {
                // Logging configuration persistence must never affect mount control.
            }

            return loggingLevel;
        }

        private static void WriteLoggingLevelProfile()
        {
            using (Profile driverProfile = new Profile())
            {
                driverProfile.DeviceType = "Telescope";

                driverProfile.WriteValue(
                    DriverProgId,
                    loggingLevelProfileName,
                    loggingLevel.ToString());
            }
        }

        private static MTS3.Core.LoggingProtocol.LoggingLevel
            ParseLoggingLevelProfileValue(string value)
        {
            if (string.Equals(
                value,
                "Off",
                StringComparison.Ordinal))
            {
                return MTS3.Core.LoggingProtocol.LoggingLevel.Off;
            }

            if (string.Equals(
                value,
                "Troubleshooting",
                StringComparison.Ordinal))
            {
                return MTS3.Core.LoggingProtocol.LoggingLevel.Troubleshooting;
            }

            if (string.Equals(
                value,
                "Detailed",
                StringComparison.Ordinal))
            {
                return MTS3.Core.LoggingProtocol.LoggingLevel.Detailed;
            }

            return MTS3.Core.LoggingProtocol.LoggingLevel.Off;
        }

        /// <summary>
        /// Read the device configuration from the ASCOM Profile store
        /// </summary>
        internal static void ReadProfile()
        {
            using (Profile driverProfile = new Profile())
            {
                driverProfile.DeviceType = "Telescope";

                ApplyLoggingLevel(
                    ParseLoggingLevelProfileValue(
                        driverProfile.GetValue(
                            DriverProgId,
                            loggingLevelProfileName,
                            string.Empty,
                            loggingLevelDefault)));

                comPort = driverProfile.GetValue(
                    DriverProgId,
                    comPortProfileName,
                    string.Empty,
                    comPortDefault);

                siteLatitude = ReadNullableProfileDouble(
                    driverProfile,
                    siteLatitudeProfileName,
                    siteLatitudeDefault,
                    -90.0,
                    90.0);

                siteLongitude = ReadNullableProfileDouble(
                    driverProfile,
                    siteLongitudeProfileName,
                    siteLongitudeDefault,
                    -180.0,
                    180.0);

                siteElevation = ReadNullableProfileDouble(
                    driverProfile,
                    siteElevationProfileName,
                    siteElevationDefault,
                    -300.0,
                    10000.0);
            }
        }

        private static double? ReadNullableProfileDouble(
    Profile driverProfile,
    string profileName,
    string defaultValue,
    double minimum,
    double maximum)
        {
            string storedValue = driverProfile.GetValue(
                DriverProgId,
                profileName,
                string.Empty,
                defaultValue);

            if (string.IsNullOrWhiteSpace(storedValue))
            {
                return null;
            }

            if (!double.TryParse(
                    storedValue,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double parsedValue))
            {
                LogMessage(
                    "ReadProfile",
                    $"Ignoring invalid {profileName} value: '{storedValue}'");

                return null;
            }

            if (parsedValue < minimum || parsedValue > maximum)
            {
                LogMessage(
                    "ReadProfile",
                    $"Ignoring out-of-range {profileName} value: {parsedValue}");

                return null;
            }

            return parsedValue;
        }

        /// <summary>
        /// Write the device configuration to the  ASCOM  Profile store
        /// </summary>
        internal static void WriteProfile()
        {
            double? latitudeSnapshot;
            double? longitudeSnapshot;
            double? elevationSnapshot;

            lock (siteLock)
            {
                latitudeSnapshot = siteLatitude;
                longitudeSnapshot = siteLongitude;
                elevationSnapshot = siteElevation;
            }

            using (Profile driverProfile = new Profile())
            {
                driverProfile.DeviceType = "Telescope";

                driverProfile.WriteValue(
                    DriverProgId,
                    loggingLevelProfileName,
                    loggingLevel.ToString());

                driverProfile.WriteValue(
                    DriverProgId,
                    comPortProfileName,
                    comPort);

                WriteNullableProfileDouble(
                    driverProfile,
                    siteLatitudeProfileName,
                    latitudeSnapshot);

                WriteNullableProfileDouble(
                    driverProfile,
                    siteLongitudeProfileName,
                    longitudeSnapshot);

                WriteNullableProfileDouble(
                    driverProfile,
                    siteElevationProfileName,
                    elevationSnapshot);
            }
        }

        private static void WriteNullableProfileDouble(
            Profile driverProfile,
            string profileName,
            double? value)
        {
            string storedValue = value.HasValue
                ? value.Value.ToString("R", CultureInfo.InvariantCulture)
                : string.Empty;

            driverProfile.WriteValue(
                DriverProgId,
                profileName,
                storedValue);
        }

        private static void LogSerialWireMessage(string message)
        {
            if (loggingLevel !=
                MTS3.Core.LoggingProtocol.LoggingLevel.Detailed)
            {
                return;
            }

            LogMessage(
                "SerialTransport",
                message);
        }

        /// <summary>
        /// Log helper function that takes identifier and message strings
        /// </summary>
        /// <param name="identifier"></param>
        /// <param name="message"></param>
        internal static void LogMessage(string identifier, string message)
        {
            tl.LogMessageCrLf(identifier, message);
        }

        /// <summary>
        /// Log helper function that takes formatted strings and arguments
        /// </summary>
        /// <param name="identifier"></param>
        /// <param name="message"></param>
        /// <param name="args"></param>
        internal static void LogMessage(string identifier, string message, params object[] args)
        {
            var msg = string.Format(message, args);
            LogMessage(identifier, msg);
        }
        #endregion
    }
}

