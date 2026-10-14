//
// ASCOM.MtsMTS3Telescope.Telescope Local COM Server
//
// This is the core of a managed COM Local Server, capable of serving
// multiple instances of multiple interfaces, within a single
// executable. This implements the equivalent functionality of VB6
// which has been extensively used in ASCOM for drivers that provide
// multiple interfaces to multiple clients (e.g. Meade Telescope
// and Focuser) as well as hubs (e.g., POTH).
//
// Written by: Robert B. Denny (Version 1.0.1, 29-May-2007)
// Modified by Chris Rowland and Peter Simpson to allow use with multiple devices of the same type March 2011
//
//
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ASCOM.LocalServer.Support;
using ASCOM.Utilities;
using Microsoft.Win32;

namespace ASCOM.LocalServer
{
    internal enum UnregistrationOutcome
    {
        Completed = 0,
        Failed = 1,
        ProfileWarning = 2
    }

    public static class Server
    {

        #region Variables

        private static uint mainThreadId; // Stores the main thread's thread id.
        private static bool startedByCOM; // True if server started by COM (-embedding)
        private static bool centerAutoLaunchHandled;
        private static int driversInUseCount; // Keeps a count on the total number of objects alive.
        private static int serverLockCount; // Keeps a lock count on this application.
        private static ArrayList driverTypes; // Served COM object types
        private static List<ClassFactory> classFactories; // Served COM object class factories
        private static string localServerAppId = "{a10a8b87-79c4-4812-85bd-3d23789b9877}"; // Our AppId
        private static readonly Object lockObject = new object(); // Counter lock object
        private static TraceLogger TL; // TraceLogger for Local Server diagnostic logging.
        private static bool registrationOrUnregistrationCommand; // Explicit register/unregister command mode.
        private static Task GCTask; // The garbage collection task
        private static CancellationTokenSource GCTokenSource; // Token source used to end periodic garbage collection.

        #endregion

        #region Local Server entry point (main)

        private static bool IsRegistrationOrUnregistrationCommand(string[] args)
        {
            if (args == null || args.Length == 0)
            {
                return false;
            }

            switch (args[0].ToLowerInvariant())
            {
                case "-register":
                case "/register":
                case "-regserver":
                case "/regserver":
                case "-unregister":
                case "/unregister":
                case "-unregserver":
                case "/unregserver":
                    return true;

                default:
                    return false;
            }
        }

        private static bool ShouldDisplayRegistrationFailureDialog(bool isRegistrationCommand)
        {
            return !isRegistrationCommand;
        }

        // Diagnostic failures must never determine registration results.
        private static void TryRegistrationDiagnostic(Action diagnostic)
        {
            try
            {
                diagnostic?.Invoke();
            }
            catch (Exception)
            {
                // Logging is optional for registration commands.
            }
        }

        private static void TryDisposeRegistrationLogger(Action dispose)
        {
            try
            {
                dispose?.Invoke();
            }
            catch (Exception)
            {
                // Preserve the registration/unregistration exit code.
            }
        }

        private static void WriteLocalServerDiagnostic(Action diagnostic)
        {
            if (registrationOrUnregistrationCommand)
                TryRegistrationDiagnostic(diagnostic);
            else
                diagnostic();
        }
        internal static void ApplyLoggingLevelToLocalServer(
            global::MTS3.Core.LoggingProtocol.LoggingLevel level)
        {
            if (TL == null)
            {
                return;
            }

            switch (level)
            {
                case global::MTS3.Core.LoggingProtocol.LoggingLevel.Troubleshooting:
                case global::MTS3.Core.LoggingProtocol.LoggingLevel.Detailed:
                    TL.Enabled = true;
                    return;

                case global::MTS3.Core.LoggingProtocol.LoggingLevel.Off:
                default:
                    TL.Enabled = false;
                    return;
            }
        }

        internal static MTS3.Core.LoggingProtocol.LoggingLevel SetLoggingLevelFromCenter(
            MTS3.Core.LoggingProtocol.LoggingLevel level)
        {
            MTS3.Core.LoggingProtocol.LoggingLevel appliedLevel =
                global::ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware.SetLoggingLevel(
                    level);

            ApplyLoggingLevelToLocalServer(
                appliedLevel);

            return appliedLevel;
        }

        private static bool TryBeginCenterAutoLaunch(
            bool connected)
        {
            if (!connected)
            {
                return false;
            }

            lock (lockObject)
            {
                if (centerAutoLaunchHandled)
                {
                    return false;
                }

                centerAutoLaunchHandled = true;
                return true;
            }
        }

        private static void HandleHardwareConnectionChanged(
            bool connected)
        {
            if (!TryBeginCenterAutoLaunch(
                    connected))
            {
                return;
            }

            TryLaunchCenter();
        }

        private static void TryLaunchCenter()
        {
            try
            {
                int currentSessionId;

                using (Process currentProcess =
                    Process.GetCurrentProcess())
                {
                    currentSessionId =
                        currentProcess.SessionId;
                }

                Process[] centerProcesses =
                    Process.GetProcessesByName(
                        "MTS3.Ascom.Center");

                try
                {
                    foreach (Process centerProcess in centerProcesses)
                    {
                        if (centerProcess.SessionId == currentSessionId)
                        {
                            TL.LogMessage(
                                "CenterAutoLaunch",
                                "Center is already running in this Windows session.");

                            return;
                        }
                    }
                }
                finally
                {
                    foreach (Process centerProcess in centerProcesses)
                    {
                        centerProcess.Dispose();
                    }
                }

                string centerPath =
                    Path.Combine(
                        Application.StartupPath,
                        "MTS3.Ascom.Center.exe");

                if (!File.Exists(
                        centerPath))
                {
                    TL.LogMessage(
                        "CenterAutoLaunch",
                        $"Center executable was not found: {centerPath}");

                    return;
                }

                ProcessStartInfo processStartInfo =
                    new ProcessStartInfo
                    {
                        FileName = centerPath,
                        WorkingDirectory = Application.StartupPath
                    };

                using (Process startedCenter =
                    Process.Start(
                        processStartInfo))
                {
                }

                TL.LogMessage(
                    "CenterAutoLaunch",
                    $"Started Center: {centerPath}");
            }
            catch (Exception ex)
            {
                try
                {
                    TL.LogMessageCrLf(
                        "CenterAutoLaunch",
                        $"Center auto-launch failed. " +
                        $"ASCOM operation will continue normally.\r\n{ex}");
                }
                catch
                {
                    // Center auto-launch is optional and must remain fail-open.
                }
            }
        }

        /// <summary>
        /// Creates the process-owned Framing control bridge for the
        /// current Windows session without starting its transport.
        /// </summary>
        internal static
            global::ASCOM.LocalServer.FramingControl.FramingControlBridge
            CreateFramingControlBridge(
                Action requestStopProgress)
        {
            return
                CreateFramingControlBridge(
                    requestStopProgress,
                    () => { },
                    () => { });
        }

        internal static
            global::ASCOM.LocalServer.FramingControl.FramingControlBridge
            CreateFramingControlBridge(
                Action requestStopProgress,
                Action requestWatchdogStart,
                Action requestWatchdogStop)
        {
            if (requestStopProgress == null)
            {
                throw new ArgumentNullException(
                    nameof(requestStopProgress));
            }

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

            string pipeName =
                global::MTS3.Core.FramingProtocol.FramingWireProtocol
                    .CreateFramingPipeName(
                        Process.GetCurrentProcess().SessionId);

            return
                new global::ASCOM.LocalServer.FramingControl.FramingControlBridge(
                    pipeName,
                    global::ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware
                        .TryStartFraming,
                    global::ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware
                        .StopFraming,
                    requestStopProgress,
                    requestWatchdogStart,
                    requestWatchdogStop,
                    null);
        }

        /// <summary>
        /// Starts the optional Framing control bridge without allowing
        /// Framing IPC startup failure to terminate the Local Server.
        /// </summary>
        internal static bool TryStartFramingControlBridge(
            global::ASCOM.LocalServer.FramingControl.FramingControlBridge framingBridge)
        {
            if (framingBridge == null)
            {
                return false;
            }

            try
            {
                framingBridge.Start();
                return true;
            }
            catch
            {
                try
                {
                    framingBridge.Dispose();
                }
                catch
                {
                    // Framing IPC is optional. Cleanup failure must not
                    // replace the original fail-soft startup result.
                }

                return false;
            }
        }

        /// <summary>
        /// Creates the asynchronous Main-thread request used after a
        /// successful Framing STOP. Calling the returned action only
        /// posts the Timer-start action; it does not start the Timer
        /// synchronously on the Named Pipe callback thread.
        /// </summary>
        internal static Action CreateFramingStopProgressRequest(
            SynchronizationContext synchronizationContext,
            Action startProgressTimer)
        {
            if (synchronizationContext == null)
            {
                throw new ArgumentNullException(
                    nameof(synchronizationContext));
            }

            if (startProgressTimer == null)
            {
                throw new ArgumentNullException(
                    nameof(startProgressTimer));
            }

            return
                () => synchronizationContext.Post(
                    state => startProgressTimer(),
                    null);
        }
        private const int FramingHeartbeatTimeoutMilliseconds =
            2000;

        private const int FramingWatchdogIntervalMilliseconds =
            250;

        /// <summary>
        /// Creates the disabled Framing Heartbeat watchdog Timer.
        /// The Local Server lifecycle owner decides when to start it.
        /// </summary>
        internal static System.Windows.Forms.Timer
            CreateFramingHeartbeatWatchdogTimer(
                global::ASCOM.LocalServer.FramingControl.FramingControlBridge framingBridge)
        {
            return
                CreateFramingHeartbeatWatchdogTimer(
                    framingBridge,
                    () => false,
                    () => { });
        }

        /// <summary>
        /// Creates the existing Framing Heartbeat watchdog Timer with the
        /// retained final-disconnect safety resolver owned by the same Timer.
        ///
        /// The retained hardware safety condition has priority over ordinary
        /// Heartbeat expiry so physical-stop progression cannot begin while
        /// final-disconnect STOP delivery remains unresolved.
        /// </summary>
        internal static System.Windows.Forms.Timer
            CreateFramingHeartbeatWatchdogTimer(
                global::ASCOM.LocalServer.FramingControl.FramingControlBridge framingBridge,
                Func<bool> resolveRetainedFinalDisconnectSafetyStop,
                Action recheckServerExit)
        {
            if (framingBridge == null)
            {
                throw new ArgumentNullException(
                    nameof(framingBridge));
            }

            if (resolveRetainedFinalDisconnectSafetyStop == null)
            {
                throw new ArgumentNullException(
                    nameof(resolveRetainedFinalDisconnectSafetyStop));
            }

            if (recheckServerExit == null)
            {
                throw new ArgumentNullException(
                    nameof(recheckServerExit));
            }

            System.Windows.Forms.Timer timer =
                new System.Windows.Forms.Timer
                {
                    Interval =
                        FramingWatchdogIntervalMilliseconds
                };

            timer.Tick +=
                (sender, eventArgs) =>
                {
                    bool retainedFinalDisconnectCompleted;

                    try
                    {
                        retainedFinalDisconnectCompleted =
                            framingBridge
                                .TryResolveRetainedFinalDisconnect(
                                    resolveRetainedFinalDisconnectSafetyStop);
                    }
                    catch
                    {
                        // Retained final-disconnect safety has priority.
                        // Do not allow ordinary Heartbeat expiry to issue a
                        // competing STOP or start physical progression.
                        return;
                    }

                    if (retainedFinalDisconnectCompleted)
                    {
                        timer.Stop();

                        recheckServerExit();

                        return;
                    }

                    try
                    {
                        bool handledHeartbeatTimeout =
                            framingBridge.TryHandleHeartbeatTimeout(
                                TimeSpan.FromMilliseconds(
                                    FramingHeartbeatTimeoutMilliseconds));

                        if (!handledHeartbeatTimeout)
                        {
                            framingBridge.TryRetryFailedStop();
                        }
                    }
                    catch
                    {
                        // Framing safety is fail-closed. Bridge state remains
                        // authoritative; a failed STOP remains unresolved and
                        // the next watchdog Tick may retry it.
                    }
                };

            return timer;
        }
        /// <summary>
        /// Creates the disabled Framing physical-stop progress Timer.
        /// The Local Server lifecycle owner decides when to start it.
        /// </summary>
        internal static System.Windows.Forms.Timer
            CreateFramingStopProgressTimer(
                global::ASCOM.LocalServer.FramingControl.FramingControlBridge framingBridge,
                Func<bool> progressFramingStop)
        {
            if (framingBridge == null)
            {
                throw new ArgumentNullException(
                    nameof(framingBridge));
            }

            if (progressFramingStop == null)
            {
                throw new ArgumentNullException(
                    nameof(progressFramingStop));
            }

            System.Windows.Forms.Timer timer =
                new System.Windows.Forms.Timer
                {
                    Interval = 500
                };

            timer.Tick +=
                (sender, eventArgs) =>
                {
                    try
                    {
                        if (framingBridge.TryProgressStop(
                                progressFramingStop))
                        {
                            timer.Stop();
                        }
                    }
                    catch
                    {
                        // Physical-stop confirmation is fail-closed.
                        // A progress failure keeps Framing Stopping and
                        // leaves the progress Timer enabled for a later
                        // attempt without terminating the message loop.
                    }
                };

            return timer;
        }

        /// <summary>
        /// Activates the optional Framing control transport while
        /// leaving the physical-stop progress Timer disabled until
        /// a successful STOP requests progression.
        /// </summary>
        internal static bool TryActivateFramingControlBridge(
            global::ASCOM.LocalServer.FramingControl.FramingControlBridge framingBridge,
            System.Windows.Forms.Timer framingProgressTimer)
        {
            if (framingBridge == null ||
                framingProgressTimer == null)
            {
                return false;
            }

            try
            {
                if (!TryStartFramingControlBridge(
                        framingBridge))
                {
                    DisposeFramingControlResources(
                        framingBridge,
                        framingProgressTimer);

                    return false;
                }

                return true;
            }
            catch (Exception)
            {
                DisposeFramingControlResources(
                    framingBridge,
                    framingProgressTimer);

                return false;
            }
        }

        /// <summary>
        /// Activates Framing control while leaving both Framing Timers
        /// disabled until the active session or successful STOP requests them.
        /// </summary>
        internal static bool TryActivateFramingControlBridge(
            global::ASCOM.LocalServer.FramingControl.FramingControlBridge framingBridge,
            System.Windows.Forms.Timer framingProgressTimer,
            System.Windows.Forms.Timer framingWatchdogTimer)
        {
            if (framingBridge == null ||
                framingProgressTimer == null ||
                framingWatchdogTimer == null)
            {
                return false;
            }

            try
            {

                if (!TryStartFramingControlBridge(
                        framingBridge))
                {
                    DisposeFramingControlResources(
                        framingBridge,
                        framingProgressTimer,
                        framingWatchdogTimer);

                    return false;
                }

                return true;
            }
            catch (Exception)
            {
                DisposeFramingControlResources(
                    framingBridge,
                    framingProgressTimer,
                    framingWatchdogTimer);

                return false;
            }
        }

        /// <summary>
        /// Releases process-owned Framing resources without allowing
        /// optional Framing cleanup failure to block later shutdown.
        /// </summary>
        internal static void DisposeFramingControlResources(
            global::ASCOM.LocalServer.FramingControl.FramingControlBridge framingBridge,
            System.Windows.Forms.Timer framingProgressTimer)
        {
            if (framingProgressTimer != null)
            {
                try
                {
                    framingProgressTimer.Stop();
                }
                catch (Exception)
                {
                    // Continue with remaining optional cleanup.
                }

                try
                {
                    framingProgressTimer.Dispose();
                }
                catch (Exception)
                {
                    // Continue to the Framing bridge cleanup.
                }
            }

            if (framingBridge != null)
            {
                try
                {
                    framingBridge.Dispose();
                }
                catch (Exception)
                {
                    // Framing cleanup must not block Local Server shutdown.
                }
            }
        }

        internal static void DisposeFramingControlResources(
            global::ASCOM.LocalServer.FramingControl.FramingControlBridge framingBridge,
            System.Windows.Forms.Timer framingProgressTimer,
            System.Windows.Forms.Timer framingWatchdogTimer)
        {
            if (framingProgressTimer != null)
            {
                try
                {
                    framingProgressTimer.Stop();
                }
                catch (Exception)
                {
                    // Continue with remaining optional cleanup.
                }
            }

            if (framingWatchdogTimer != null)
            {
                try
                {
                    framingWatchdogTimer.Stop();
                }
                catch (Exception)
                {
                    // Continue with remaining optional cleanup.
                }
            }

            if (framingProgressTimer != null)
            {
                try
                {
                    framingProgressTimer.Dispose();
                }
                catch (Exception)
                {
                    // Continue with remaining optional cleanup.
                }
            }

            if (framingWatchdogTimer != null)
            {
                try
                {
                    framingWatchdogTimer.Dispose();
                }
                catch (Exception)
                {
                    // Continue to the Framing bridge cleanup.
                }
            }

            if (framingBridge != null)
            {
                try
                {
                    framingBridge.Dispose();
                }
                catch (Exception)
                {
                    // Framing cleanup must not block Local Server shutdown.
                }
            }
        }

        /// <summary>
        /// Main server entry point
        /// </summary>
        /// <param name="args">Command line parameters</param>
        [STAThread]
        static void Main(string[] args)
        {
            registrationOrUnregistrationCommand = IsRegistrationOrUnregistrationCommand(args);
            if (registrationOrUnregistrationCommand)
            {
                // Fail closed until registration or unregistration
                // explicitly reports its outcome.
                Environment.ExitCode = 1;

                try
                {
                    // Diagnostics are optional. Even initialization
                    // failure must not block the registration command.
                    TryRegistrationDiagnostic(() =>
                    {
                        TL = new TraceLogger(
                            "", "MtsMTS3Telescope.LocalServer");
                        TL.Enabled = true;
                    });

                    TryRegistrationDiagnostic(
                        () => TL?.LogMessage("Main", "Server started"));
                    TryRegistrationDiagnostic(
                        () => TL?.LogMessage("Main", "Loading drivers"));

                    if (!PopulateListOfAscomDrivers())
                        return;

                    TryRegistrationDiagnostic(
                        () => TL?.LogMessage(
                            "Main", "Processing command-line arguments"));

                    ProcessArguments(args);
                }
                catch (Exception ex)
                {
                    // Unexpected registration failures must return
                    // failure even when diagnostics are unavailable.
                    Environment.ExitCode = 1;
                    TryRegistrationDiagnostic(
                        () => TL?.LogMessageCrLf(
                            "Main", $"Registration command failed: {ex}"));
                }
                finally
                {
                    TryDisposeRegistrationLogger(
                        () => TL?.Dispose());
                }

                return;
            }

            // Create the Local Server logger disabled until the configured Logging Level is known.
            TL = new TraceLogger("", "MtsMTS3Telescope.LocalServer")
            {
                Enabled = registrationOrUnregistrationCommand
            };

            if (!IsRegistrationOrUnregistrationCommand(args))
            {
                try
                {
                    ApplyLoggingLevelToLocalServer(
                        global::ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware.CurrentLoggingLevel);
                }
                catch (Exception)
                {
                    // Logging configuration is optional and must never block Local Server startup.
                    ApplyLoggingLevelToLocalServer(
                        global::MTS3.Core.LoggingProtocol.LoggingLevel.Off);
                }
            }

            TL.LogMessage("Main", $"Server started");

            // Load driver COM assemblies and get types, ending the program if something goes wrong.
            TL.LogMessage("Main", $"Loading drivers");
            if (!PopulateListOfAscomDrivers())
            {
                if (IsRegistrationOrUnregistrationCommand(args))
                {
                    Environment.ExitCode = 1;
                }

                return;
            }

            // Process command line arguments e.g. to Register/Unregister drivers, ending the program if required.
            TL.LogMessage("Main", $"Processing command-line arguments");
            if (!ProcessArguments(args)) return;

            // Initialize variables.
            TL.LogMessage("Main", $"Initialising variables");
            driversInUseCount = 0;
            serverLockCount = 0;
            mainThreadId = GetCurrentThreadId();
            Thread.CurrentThread.Name = "MtsMTS3Telescope Local Server Thread";

            // Create and configure the local server host form that runs the Windows message loop required to support driver operation
            TL.LogMessage("Main", $"Creating host form");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            SynchronizationContext framingSynchronizationContext =
                null;

            try
            {
                framingSynchronizationContext =
                    new System.Windows.Forms.WindowsFormsSynchronizationContext();

                SynchronizationContext.SetSynchronizationContext(
                    framingSynchronizationContext);
            }
            catch (Exception)
            {
                // Framing is optional. If the Main-thread marshal
                // context cannot be established, normal Local Server
                // startup continues and Framing is disabled later.
                framingSynchronizationContext =
                    null;
            }

            HardwareSupportDiagnosticEvents.HardwareConnectionChanged +=
                HandleHardwareConnectionChanged;

            // Register the class factories of the served objects
            TL.LogMessage("Main", $"Registering class factories");
            bool registrationSucceeded;
            try
            {
                registrationSucceeded = RegisterClassFactories();
            }
            catch (Exception ex)
            {
                TL.LogMessageCrLf("Main", $"Fatal class factory startup failure. Local server startup will terminate.\r\n{ex}");
                TL.Dispose();
                return;
            }

            if (!registrationSucceeded)
            {
                TL.LogMessage("Main", "Class factory startup failed. Local server startup will terminate.");
                TL.Dispose();
                return;
            }

            global::ASCOM.LocalServer.Logging.NamedPipeLoggingTransport loggingTransport =
                null;

            try
            {
                string loggingPipeName =
                    global::MTS3.Core.LoggingProtocol.LoggingWireProtocol
                        .CreateLoggingPipeName(
                            Process.GetCurrentProcess().SessionId);

                loggingTransport =
                    new global::ASCOM.LocalServer.Logging.NamedPipeLoggingTransport(
                        loggingPipeName,
                        () =>
                            global::ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware
                                .CurrentLoggingLevel,
                        SetLoggingLevelFromCenter,
                        null);

                loggingTransport.Start();
            }
            catch (Exception ex)
            {
                if (loggingTransport != null)
                {
                    global::ASCOM.LocalServer.Logging.NamedPipeLoggingTransport failedLoggingTransport =
                        loggingTransport;

                    loggingTransport =
                        null;

                    try
                    {
                        failedLoggingTransport.Dispose();
                    }
                    catch (Exception)
                    {
                        // Logging transport cleanup must remain fail-open.
                    }
                }

                try
                {
                    TL.LogMessageCrLf(
                        "Main",
                        "Logging settings transport startup failed and was disabled. " +
                        "Local server will continue normally.\r\n" + ex);
                }
                catch (Exception)
                {
                    // Logging diagnostics must never block Local Server startup.
                }
            }
            SupportBridge supportBridge = new SupportBridge();

            // Start the garbage collection thread.
            TL.LogMessage("Main", $"Starting garbage collection");
            StartGarbageCollection(10000);
            TL.LogMessage("Main", $"Garbage collector thread started");

            global::ASCOM.LocalServer.FramingControl.FramingControlBridge framingBridge =
                null;

            System.Windows.Forms.Timer framingProgressTimer =
                null;

            System.Windows.Forms.Timer framingWatchdogTimer =
                null;

            try
            {
                Action requestStopProgress =
                    CreateFramingStopProgressRequest(
                        framingSynchronizationContext,
                        () =>
                        {
                            if (framingProgressTimer != null)
                            {
                                framingProgressTimer.Start();
                            }
                        });

                Action requestWatchdogStart =
                    () => framingSynchronizationContext.Post(
                        state =>
                        {
                            if (framingWatchdogTimer != null)
                            {
                                framingWatchdogTimer.Start();
                            }
                        },
                        null);

                Action requestWatchdogStop =
                    () => framingSynchronizationContext.Post(
                        state =>
                        {
                            if (framingWatchdogTimer != null)
                            {
                                framingWatchdogTimer.Stop();
                            }
                        },
                        null);

                framingBridge =
                    CreateFramingControlBridge(
                        requestStopProgress,
                        requestWatchdogStart,
                        requestWatchdogStop);

                framingProgressTimer =
                    CreateFramingStopProgressTimer(
                        framingBridge,
                        global::ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware
                            .ProgressFramingStop);

                framingWatchdogTimer =
                    CreateFramingHeartbeatWatchdogTimer(
                        framingBridge,
                        global::ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware
                            .TryResolveRetainedFramingFinalDisconnectSafetyStop,
                        ExitIf);

                if (!TryActivateFramingControlBridge(
                        framingBridge,
                        framingProgressTimer,
                        framingWatchdogTimer))
                {
                    framingBridge =
                        null;

                    framingProgressTimer =
                        null;

                    framingWatchdogTimer =
                        null;

                    TL.LogMessage(
                        "Main",
                        "Framing control startup was unavailable. " +
                        "Local server will continue without Framing control.");
                }
            }
            catch (Exception ex)
            {
                TL.LogMessageCrLf(
                    "Main",
                    $"Framing control startup failed and was disabled. " +
                    $"Local server will continue without Framing control.\r\n{ex}");
            }

            // Start the message loop to serialize incoming calls to the served driver COM objects.
            try
            {
                TL.LogMessage("Main", $"Starting application");
                Application.Run();
                TL.LogMessage("Main", $"Application has ended");
            }
            finally
            {
                HardwareSupportDiagnosticEvents.HardwareConnectionChanged -=
                    HandleHardwareConnectionChanged;

                DisposeFramingControlResources(
                    framingBridge,
                    framingProgressTimer,
                    framingWatchdogTimer);

                if (loggingTransport != null)
                {
                    try
                    {
                        loggingTransport.Dispose();
                    }
                    catch (Exception)
                    {
                        // Logging cleanup must not block Local Server shutdown.
                    }
                }
                supportBridge.Dispose();

                // Revoke the class factories immediately without waiting until the thread has stopped
                TL.LogMessage("Main", $"Revoking class factories");
                if (RevokeClassFactories())
                {
                    TL.LogMessage("Main", $"Class factories revoked");
                }
                else
                {
                    TL.LogMessage("Main", $"Fatal class factory cleanup failure during shutdown");
                }

                // No new connections are now possible and the local server is irretrievably shutting down, so release resources in the Hardware classes
                try
                {
                    // Get all types in the local server assembly
                    Type[] types = Assembly.GetExecutingAssembly().GetTypes();

                    // Iterate over the types looking for hardware classes that need to be disposed
                    foreach (Type type in types)
                    {
                        try
                        {
                            TL.LogMessage("Main", $"Hardware disposal - Found type: {type.Name}");

                            // Get the HardwareClassAttribute attribute if present on this type
                            object[] attrbutes = type.GetCustomAttributes(typeof(HardwareClassAttribute), false);

                            // Check to see if this type has the HardwareClass attribute, which indicates that this is a hardware class.
                            if (attrbutes.Length > 0) // There is a HardwareClass attribute so call its Dispose() method
                            {
                                TL.LogMessage("Main", $"  {type.Name} is a hardware class");

                                // Only process static classes that don't have instances here.
                                if (type.IsAbstract & type.IsSealed) // This type is a static class
                                {
                                    // Lookup the method
                                    MethodInfo disposeMethod = type.GetMethod("Dispose");

                                    // If the method is found call it
                                    if (disposeMethod != null) // a public Dispose() method was found
                                    {
                                        TL.LogMessage("Main", $"  Calling method {disposeMethod.Name} in static class {type.Name}...");

                                        // Now call Dispose()
                                        disposeMethod.Invoke(null, null);
                                        TL.LogMessage("Main", $"  {disposeMethod.Name} method called OK.");
                                    }
                                    else // No public Dispose method was found
                                    {
                                        TL.LogMessage("Main", $"  The {disposeMethod.Name} method does not contain a public Dispose() method.");
                                    }
                                }
                                else
                                {
                                    TL.LogMessage("Main", $"  Ignoring type {type.Name} because it is not static.");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            TL.LogMessageCrLf("Main", $"Exception (inner) when disposing of hardware class.\r\n{ex}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    TL.LogMessageCrLf("Main", $"Exception (outer) when disposing of hardware class.\r\n{ex}");
                }

                // Now stop the Garbage Collector thread.
                TL.LogMessage("Main", $"Stopping garbage collector");
                StopGarbageCollection();
            }

            TL.LogMessage("Main", $"Local server closing");
            TL.Dispose();

        }

        #endregion

        #region Server Lock, Object Counting, and AutoQuit on COM start-up

        /// <summary>
        /// Returns the total number of objects alive currently. 
        /// </summary>
        public static int ObjectCount
        {
            get
            {
                lock (lockObject)
                {
                    return driversInUseCount; // Return the object count
                }
            }
        }

        /// <summary>
        /// Performs a thread-safe incrementation of the object count. 
        /// </summary>
        /// <returns></returns>
        public static int IncrementObjectCount()
        {
            int newCount = Interlocked.Increment(ref driversInUseCount); // Increment the object count.
            TL.LogMessage("IncrementObjectCount", $"New object count: {newCount}");

            return newCount;
        }

        /// <summary>
        /// Performs a thread-safe decrementation the objects count.
        /// </summary>
        /// <returns></returns>
        public static int DecrementObjectCount()
        {
            int newCount = Interlocked.Decrement(ref driversInUseCount); // Decrement the object count.
            TL.LogMessage("DecrementObjectCount", $"New object count: {newCount}");

            return newCount;
        }

        /// <summary>
        /// Returns the current server lock count.
        /// </summary>
        public static int ServerLockCount
        {
            get
            {
                lock (lockObject)
                {
                    return serverLockCount; // Return the lock count
                }
            }
        }

        /// <summary>
        /// Performs a thread-safe incrementation of the server lock count. 
        /// </summary>
        /// <returns></returns>
        public static int IncrementServerLockCount()
        {
            int newCount = Interlocked.Increment(ref serverLockCount); // Increment the server lock count for this server.
            TL.LogMessage("IncrementServerLockCount", $"New server lock count: {newCount}");

            return newCount;
        }

        /// <summary>
        /// Performs a thread-safe decrementation the server lock count.
        /// </summary>
        /// <returns></returns>
        public static int DecrementServerLockLock()
        {
            int newCount = Interlocked.Decrement(ref serverLockCount); // Decrement the server lock count for this server.
            TL.LogMessage("DecrementServerLockLock", $"New server lock count: {newCount}");
            return newCount;
        }

        /// <summary>
        /// Test whether the objects count and server lock count have both dropped to zero and, if so, terminate the application.
        /// </summary>
        /// <remarks>
        /// If the counts are zero, the application is terminated by posting a WM_QUIT message to the main thread's message loop, causing it to terminate and exit.
        /// </remarks>
        public static void ExitIf()
        {
            lock (lockObject)
            {
                TL.LogMessage("ExitIf", $"Object count: {ObjectCount}, Server lock count: {serverLockCount}");
                if ((ObjectCount <= 0) && (ServerLockCount <= 0))
                {
                    if (startedByCOM)
                    {
                        TL.LogMessage("ExitIf", $"Server started by COM so shutting down the Windows message loop on the main process to end the local server.");

                        UIntPtr wParam = new UIntPtr(0);
                        IntPtr lParam = new IntPtr(0);
                        PostThreadMessage(mainThreadId, 0x0012, wParam, lParam);
                    }
                }
            }
        }

        #endregion

        #region Dynamic Driver Assembly Loader

        /// <summary>
        /// Populates the list of ASCOM drivers by searching for driver classes within the local server executable.
        /// </summary>
        /// <returns>True if successful, otherwise False</returns>
        private static bool PopulateListOfAscomDrivers()
        {
            // Initialise the driver types list
            driverTypes = new ArrayList();

            try
            {
                // Get the types contained within the local server assembly
                Assembly so = Assembly.GetExecutingAssembly(); // Get the local server assembly 
                Type[] types = so.GetTypes(); // Get the types in the assembly

                // Iterate over the types identifying those which are drivers
                foreach (Type type in types)
                {
                    WriteLocalServerDiagnostic(() => TL?.LogMessage("PopulateListOfAscomDrivers", $"Found type: {type.Name}"));

                    // Check to see if this type has the ServedClassName attribute, which indicates that this is a driver class.
                    object[] attrbutes = type.GetCustomAttributes(typeof(ServedClassNameAttribute), false);
                    if (attrbutes.Length > 0) // There is a ServedClassName attribute on this class so it is a driver
                    {
                        WriteLocalServerDiagnostic(() => TL?.LogMessage("PopulateListOfAscomDrivers", $"  {type.Name} is a driver assembly"));
                        driverTypes.Add(type); // Add the driver type to the list
                    }
                }
                WriteLocalServerDiagnostic(() => TL?.BlankLine());

                // Log discovered drivers
                WriteLocalServerDiagnostic(() => TL?.LogMessage("PopulateListOfAscomDrivers", $"Found {driverTypes.Count} drivers"));
                foreach (Type type in driverTypes)
                {
                    WriteLocalServerDiagnostic(() => TL?.LogMessage("PopulateListOfAscomDrivers", $"Found Driver : {type.Name}"));
                }
                WriteLocalServerDiagnostic(() => TL?.BlankLine());
            }
            catch (Exception e)
            {
                if (registrationOrUnregistrationCommand)
                    TryRegistrationDiagnostic(() => TL?.LogMessageCrLf(
                        "PopulateListOfAscomDrivers", $"Exception: {e}"));
                else
                    TL.LogMessageCrLf("PopulateListOfAscomDrivers", $"Exception: {e}");
                if (ShouldDisplayRegistrationFailureDialog(registrationOrUnregistrationCommand))
                    MessageBox.Show($"Failed to load served COM class assembly from within this local server - {e.Message}", "Rotator Simulator", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                return false;
            }

            return true;
        }

        #endregion

        #region COM Registration and Unregistration

        /// <summary>
        /// Register drivers contained in this local server. (Must run as Administrator.)
        /// </summary>
        /// <remarks>
        /// Do everything to register this for COM. Never use REGASM on this exe assembly! It would create InProcServer32 entries which would prevent proper activation!
        /// Using the list of COM object types generated during dynamic assembly loading, this method registers each driver for COM and registers it for ASCOM. 
        /// It also adds DCOM info for the local server itself, so it can be activated via an outbound connection from TheSky.
        /// </remarks>
        private static bool RegisterObjects()
        {
            // Request administrator privilege if we don't already have it
            if (!IsAdministrator)
            {
                return ElevateRegistration();
            }

            if (driverTypes == null || driverTypes.Count == 0)
            {
                WriteLocalServerDiagnostic(() => TL?.LogMessage("RegisterObjects", "No ASCOM drivers found for registration."));
                return false;
            }

            // If we reach here, we're running elevated

            // Initialise variables
            Assembly executingAssembly = Assembly.GetExecutingAssembly();
            Attribute assemblyTitleAttribute = Attribute.GetCustomAttribute(executingAssembly, typeof(AssemblyTitleAttribute));
            string assemblyTitle = ((AssemblyTitleAttribute)assemblyTitleAttribute).Title;
            assemblyTitleAttribute = Attribute.GetCustomAttribute(executingAssembly, typeof(AssemblyDescriptionAttribute));
            string assemblyDescription = ((AssemblyDescriptionAttribute)assemblyTitleAttribute).Description;

            // Set the local server's DCOM/AppID information
            try
            {
                WriteLocalServerDiagnostic(() => TL?.LogMessage("RegisterObjects", $"Setting local server's APPID"));

                // Set HKCR\APPID\appid
                using (RegistryKey appIdKey = Registry.ClassesRoot.CreateSubKey($"APPID\\{localServerAppId}"))
                {
                    appIdKey.SetValue(null, assemblyDescription);
                    appIdKey.SetValue("AppID", localServerAppId);
                    appIdKey.SetValue("AuthenticationLevel", 1, RegistryValueKind.DWord);
                    appIdKey.SetValue("RunAs", "Interactive User", RegistryValueKind.String); // Added to ensure that only one copy of the local server runs if the user uses both elevated and non-elevated clients concurrently
                }

                // Set HKCR\APPID\exename.ext
                using (RegistryKey exeNameKey = Registry.ClassesRoot.CreateSubKey($"APPID\\{Application.ExecutablePath.Substring(Application.ExecutablePath.LastIndexOf('\\') + 1)}"))
                {
                    exeNameKey.SetValue("AppID", localServerAppId);
                }
                WriteLocalServerDiagnostic(() => TL?.LogMessage("RegisterObjects", $"APPID set successfully"));
            }
            catch (Exception ex)
            {
                TryRegistrationDiagnostic(() => TL?.LogMessageCrLf("RegisterObjects", $"Setting AppID exception: {ex}"));
                if (ShouldDisplayRegistrationFailureDialog(registrationOrUnregistrationCommand))
                    MessageBox.Show("Error while registering the server:\n" + ex.ToString(), "ASCOM.MtsMTS3Telescope.Telescope", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                return false;
            }

            // Register each discovered driver
            foreach (Type driverType in driverTypes)
            {
                WriteLocalServerDiagnostic(() => TL?.LogMessage("RegisterObjects", $"Creating COM registration for {driverType.Name}"));
                bool bFail = false;
                try
                {
                    // HKCR\CLSID\clsid
                    string clsId = Marshal.GenerateGuidForType(driverType).ToString("B");
                    string progId = Marshal.GenerateProgIdForType(driverType);
                    string deviceType = driverType.Name; // Generate device type from the Class name
                    WriteLocalServerDiagnostic(() => TL?.LogMessage("RegisterObjects", $"Assembly title: {assemblyTitle}, ASsembly description: {assemblyDescription}, CLSID: {clsId}, ProgID: {progId}, Device type: {deviceType}"));

                    using (RegistryKey clsIdKey = Registry.ClassesRoot.CreateSubKey($"CLSID\\{clsId}"))
                    {
                        clsIdKey.SetValue(null, progId);
                        clsIdKey.SetValue("AppId", localServerAppId);
                        using (RegistryKey implementedCategoriesKey = clsIdKey.CreateSubKey("Implemented Categories"))
                        {
                            implementedCategoriesKey.CreateSubKey("{62C8FE65-4EBB-45e7-B440-6E39B2CDBF29}");
                        }

                        using (RegistryKey progIdKey = clsIdKey.CreateSubKey("ProgId"))
                        {
                            progIdKey.SetValue(null, progId);
                        }
                        clsIdKey.CreateSubKey("Programmable");

                        using (RegistryKey localServer32Key = clsIdKey.CreateSubKey("LocalServer32"))
                        {
                            localServer32Key.SetValue(null, $"\"{Application.ExecutablePath}\"");
                        }
                    }

                    // HKCR\CLSID\progid
                    using (RegistryKey progIdKey = Registry.ClassesRoot.CreateSubKey(progId))
                    {
                        progIdKey.SetValue(null, assemblyTitle);
                        using (RegistryKey clsIdKey = progIdKey.CreateSubKey("CLSID"))
                        {
                            clsIdKey.SetValue(null, clsId);
                        }
                    }

                    // Pull the display name from the ServedClassName attribute.
                    assemblyTitleAttribute = Attribute.GetCustomAttribute(driverType, typeof(ServedClassNameAttribute));
                    string chooserName = ((ServedClassNameAttribute)assemblyTitleAttribute).DisplayName ?? "MultiServer";
                    WriteLocalServerDiagnostic(() => TL?.LogMessage("RegisterObjects", $"Registering {chooserName} ({driverType.Name}) in Profile"));

                    using (var profile = new Profile())
                    {
                        profile.DeviceType = deviceType;
                        profile.Register(progId, chooserName);
                    }
                }
                catch (Exception ex)
                {
                    TryRegistrationDiagnostic(() => TL?.LogMessageCrLf("RegisterObjects", $"Driver registration exception: {ex}"));
                    if (ShouldDisplayRegistrationFailureDialog(registrationOrUnregistrationCommand))
                        MessageBox.Show("Error while registering the server:\n" + ex.ToString(), "ASCOM.MtsMTS3Telescope.Telescope", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                    bFail = true;
                }

                // Stop processing drivers if something has gone wrong
                if (bFail) return false;
            }

            return true;
        }

        /// <summary>
        /// Unregister drivers contained in this local server. (Must run as administrator.)
        /// </summary>
        private static UnregistrationOutcome UnregisterObjects()
        {
            // Never perform COM deletion without discovered drivers.
            if (driverTypes == null || driverTypes.Count == 0)
                return UnregistrationOutcome.Failed;

            try
            {
                // /unregister is used for actual uninstallation.
                // Upgrades do not invoke this command.
                return ExecuteUnregistration(
                    driverTypes,
                    localServerAppId.ToString(),
                    System.IO.Path.GetFileName(Application.ExecutablePath),
                    () => IsAdministrator,
                    ElevateUnregistration,
                    key => Registry.ClassesRoot.DeleteSubKey(key, false),
                    (deviceType, progId) =>
                    {
                        using (var profile = new Profile())
                        {
                            profile.DeviceType = deviceType;
                            return profile.IsRegistered(progId);
                        }
                    },
                    (deviceType, progId) =>
                    {
                        using (var profile = new Profile())
                        {
                            profile.DeviceType = deviceType;
                            profile.Unregister(progId);
                        }
                    },
                    message => TL.LogMessageCrLf(
                        "UnregisterObjects", message));
            }
            catch (Exception ex)
            {
                try
                {
                    TL.LogMessageCrLf(
                        "UnregisterObjects",
                        $"Unregistration adapter failed: {ex}");
                }
                catch (Exception)
                {
                    // A logging failure must not hide a fatal result.
                }

                return UnregistrationOutcome.Failed;
            }
        }

        /// <summary>
        /// Execute unregistration using explicitly supplied operations.
        /// No Windows, ASCOM, or process side effects are performed directly.
        /// </summary>
        internal static UnregistrationOutcome ExecuteUnregistration(
            IEnumerable discoveredDrivers,
            string appId,
            string executableName,
            Func<bool> isAdministrator,
            Func<UnregistrationOutcome> elevateUnregistration,
            Action<string> deleteComKey,
            Func<string, string, bool> isProfileRegistered,
            Action<string, string> unregisterProfile,
            Action<string> diagnostic)
        {
            // Never fall back to real operations when a delegate is missing.
            if (isAdministrator == null)
                throw new ArgumentNullException(nameof(isAdministrator));
            if (elevateUnregistration == null)
                throw new ArgumentNullException(nameof(elevateUnregistration));
            if (deleteComKey == null)
                throw new ArgumentNullException(nameof(deleteComKey));
            if (isProfileRegistered == null)
                throw new ArgumentNullException(nameof(isProfileRegistered));
            if (unregisterProfile == null)
                throw new ArgumentNullException(nameof(unregisterProfile));
            if (diagnostic == null)
                throw new ArgumentNullException(nameof(diagnostic));

            // Reject missing drivers before calling any supplied operation.
            if (discoveredDrivers == null)
                return UnregistrationOutcome.Failed;

            var drivers = new System.Collections.Generic.List<Type>();

            try
            {
                foreach (object item in discoveredDrivers)
                {
                    Type driverType = item as Type;
                    if (driverType == null)
                        return UnregistrationOutcome.Failed;

                    drivers.Add(driverType);
                }

                if (drivers.Count == 0)
                    return UnregistrationOutcome.Failed;

                if (string.IsNullOrWhiteSpace(appId) ||
                    string.IsNullOrWhiteSpace(executableName))
                    return UnregistrationOutcome.Failed;

                // The parent never performs deletions without elevation.
                if (!isAdministrator())
                    return elevateUnregistration();

                UnregistrationOutcome outcome = UnregistrationOutcome.Completed;

                // Existing COM deletion order is preserved.
                deleteComKey($"APPID\\{appId}");
                deleteComKey($"APPID\\{executableName}");

                foreach (Type driverType in drivers)
                {
                    string clsId =
                        Marshal.GenerateGuidForType(driverType).ToString("B");
                    string progId =
                        Marshal.GenerateProgIdForType(driverType);

                    deleteComKey($"{progId}\\CLSID");
                    deleteComKey(progId);

                    deleteComKey($"CLSID\\{clsId}\\Implemented Categories\\{{62C8FE65-4EBB-45e7-B440-6E39B2CDBF29}}");
                    deleteComKey($"CLSID\\{clsId}\\Implemented Categories");
                    deleteComKey($"CLSID\\{clsId}\\ProgId");
                    deleteComKey($"CLSID\\{clsId}\\LocalServer32");
                    deleteComKey($"CLSID\\{clsId}\\Programmable");
                    deleteComKey($"CLSID\\{clsId}");

                    // A Profile-only failure must not block file removal.
                    // COM deletion failures remain fatal.
                    try
                    {
                        if (isProfileRegistered(driverType.Name, progId))
                            unregisterProfile(driverType.Name, progId);
                    }
                    catch (Exception ex)
                    {
                        // Preserve warning even if diagnostic logging fails.
                        outcome = UnregistrationOutcome.ProfileWarning;

                        try
                        {
                            diagnostic(
                                $"ASCOM Profile unregistration warning for {driverType.Name} ({progId}): {ex}");
                        }
                        catch (Exception)
                        {
                            // Do not lose the warning state.
                        }
                    }
                }

                return outcome;
            }
            catch (Exception ex)
            {
                // Logging failure must not conceal the original failure.
                try
                {
                    diagnostic($"Unregistration failed: {ex}");
                }
                catch (Exception)
                {
                    // Keep the original failure result.
                }

                return UnregistrationOutcome.Failed;
            }
        }

        /// <summary>
        /// Test whether the session is running with elevated credentials
        /// </summary>
        private static bool IsAdministrator
        {
            get
            {
                WindowsIdentity userIdentity = WindowsIdentity.GetCurrent();
                WindowsPrincipal userPrincipal = new WindowsPrincipal(userIdentity);
                bool isAdministrator = userPrincipal.IsInRole(WindowsBuiltInRole.Administrator);

                TryRegistrationDiagnostic(
                    () => TL?.LogMessage("IsAdministrator", isAdministrator.ToString()));
                return isAdministrator;
            }
        }

        /// <summary>
        /// Elevate registration and wait for the elevated process result.
        /// </summary>
        private static bool ElevateRegistration()
        {
            ProcessStartInfo info = new ProcessStartInfo
            {
                Arguments = "/register",
                WorkingDirectory = Environment.CurrentDirectory,
                FileName = Application.ExecutablePath,
                Verb = "runas"
            };

            try
            {
                using (Process process = Process.Start(info))
                {
                    if (process == null) return false;

                    process.WaitForExit();
                    return process.ExitCode == 0;
                }
            }
            catch (Exception ex)
            {
                TryRegistrationDiagnostic(() => TL?.LogMessageCrLf("ElevateRegistration", $"Elevation failed: {ex}"));
                return false;
            }
        }

        /// <summary>
        /// Convert child-process exit codes to unregistration outcomes.
        /// Unknown codes are failures, never successes.
        /// </summary>
        private static UnregistrationOutcome DecodeUnregistrationExitCode(
            int exitCode)
        {
            switch (exitCode)
            {
                case 0:
                    return UnregistrationOutcome.Completed;

                case 2:
                    return UnregistrationOutcome.ProfileWarning;

                case 1:
                default:
                    return UnregistrationOutcome.Failed;
            }
        }

        /// <summary>
        /// Elevate unregistration and preserve the child's outcome.
        /// </summary>
        private static UnregistrationOutcome ElevateUnregistration()
        {
            ProcessStartInfo info = new ProcessStartInfo
            {
                Arguments = "/unregister",
                WorkingDirectory = Environment.CurrentDirectory,
                FileName = Application.ExecutablePath,
                Verb = "runas"
            };

            try
            {
                using (Process process = Process.Start(info))
                {
                    if (process == null)
                        return UnregistrationOutcome.Failed;

                    process.WaitForExit();

                    return DecodeUnregistrationExitCode(
                        process.ExitCode);
                }
            }
            catch (Exception ex)
            {
                try
                {
                    TL.LogMessageCrLf(
                        "ElevateUnregistration",
                        $"Elevation failed: {ex}");
                }
                catch (Exception)
                {
                    // Logging failure must not hide the failure.
                }

                return UnregistrationOutcome.Failed;
            }
        }

        /// <summary>
        /// Elevate privileges by re-running ourselves with elevation dialogue.
        /// </summary>
        /// <param name="argument">Argument to pass to ourselves</param>
        private static void ElevateSelf(string argument)
        {
            ProcessStartInfo processStartInfo = new ProcessStartInfo
            {
                Arguments = argument,
                WorkingDirectory = Environment.CurrentDirectory,
                FileName = Application.ExecutablePath,
                Verb = "runas"
            };
            try
            {
                TL.LogMessage("IsAdministrator", $"Starting elevated process");
                Process.Start(processStartInfo);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                TL.LogMessage("IsAdministrator", $"The ASCOM.MtsMTS3Telescope.Telescope was not " + (argument == "/register" ? "registered" : "unregistered because you did not allow it."));
                MessageBox.Show("The ASCOM.MtsMTS3Telescope.Telescope was not " + (argument == "/register" ? "registered" : "unregistered because you did not allow it.", "ASCOM.MtsMTS3Telescope.Telescope", MessageBoxButtons.OK, MessageBoxIcon.Warning));
            }
            catch (Exception ex)
            {
                TL.LogMessageCrLf("IsAdministrator", $"Exception: {ex}");
                MessageBox.Show(ex.ToString(), "ASCOM.MtsMTS3Telescope.Telescope", MessageBoxButtons.OK, MessageBoxIcon.Stop);
            }
            return;
        }

        #endregion

        #region Class Factory Support

        /// <summary>
        /// Register the class factories of drivers that this local server serves.
        /// </summary>
        /// <remarks>This requires the class factory name to be equal to the served class name + "ClassFactory".</remarks>
        /// <returns>True if there are no errors, otherwise false.</returns>
        private static bool RegisterClassFactories()
        {
            TL.LogMessage("RegisterClassFactories", $"Registering class factories");
            classFactories = new List<ClassFactory>();

            return ExecuteClassFactoryStartupTransaction(
                driverTypes,
                driverTypeValue =>
                {
                    Type driverType = (Type)driverTypeValue;
                    TL.LogMessage("RegisterClassFactories", $"  Creating class factory for: {driverType.Name}");
                    ClassFactory factory = new ClassFactory(driverType); // Use default context & flags
                    classFactories.Add(factory);

                    TL.LogMessage("RegisterClassFactories", $"  Registering class factory for: {driverType.Name}");
                    bool registered = factory.RegisterClassObject();
                    if (!registered)
                    {
                        TL.LogMessage("RegisterClassFactories", $"  Failed to register class factory for " + driverType.Name);
                        MessageBox.Show("Failed to register class factory for " + driverType.Name, "ASCOM.MtsMTS3Telescope.Telescope", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                        return false;
                    }

                    TL.LogMessage("RegisterClassFactories", $"  Registered class factory OK for: {driverType.Name}");
                    return true;
                },
                () =>
                {
                    TL.LogMessage("RegisterClassFactories", $"Making class factories live");
                    bool resumed = ClassFactory.ResumeClassObjects();
                    TL.LogMessage("RegisterClassFactories", resumed ? "Class factories live OK" : "Failed to make class factories live");
                    return resumed;
                },
                RollbackClassFactories);
        }

        internal static bool ExecuteClassFactoryStartupTransaction(
            IEnumerable intendedFactories,
            Func<object, bool> registerFactory,
            Func<bool> resumeClassObjects,
            Func<bool> rollbackClassFactories)
        {
            bool startupSucceeded = false;
            Exception startupException = null;

            try
            {
                foreach (object factory in intendedFactories)
                {
                    if (!registerFactory(factory)) return false;
                }

                if (!resumeClassObjects()) return false;

                startupSucceeded = true;
                return true;
            }
            catch (Exception ex)
            {
                startupException = ex;
                throw;
            }
            finally
            {
                if (!startupSucceeded)
                {
                    bool rollbackSucceeded;
                    Exception rollbackException = null;

                    try
                    {
                        rollbackSucceeded = rollbackClassFactories();
                    }
                    catch (Exception ex)
                    {
                        rollbackException = ex;
                        rollbackSucceeded = false;
                    }

                    if (!rollbackSucceeded)
                    {
                        string rollbackDetails = rollbackException == null
                            ? string.Empty
                            : $" Rollback exception: {rollbackException}";

                        throw new System.InvalidOperationException(
                            "Fatal class factory cleanup failure: rollback could not revoke every active registration." + rollbackDetails,
                            startupException ?? rollbackException);
                    }
                }
            }
        }

        private static bool RollbackClassFactories()
        {
            TL.LogMessage("RollbackClassFactories", "Rolling back class factory registrations");

            Func<bool> suspendClassObjects = () =>
            {
                try
                {
                    bool suspended = ClassFactory.SuspendClassObjects();
                    if (!suspended) TL.LogMessage("RollbackClassFactories", "Failed to suspend class factories; continuing revocation");
                    return suspended;
                }
                catch (Exception ex)
                {
                    TL.LogMessageCrLf("RollbackClassFactories", $"Exception suspending class factories; continuing revocation\r\n{ex}");
                    return false;
                }
            };

            Func<object, bool> revokeClassFactory = factoryValue =>
            {
                try
                {
                    bool revoked = ((ClassFactory)factoryValue).RevokeClassObject();
                    if (!revoked) TL.LogMessage("RollbackClassFactories", "Failed to revoke an active class factory registration");
                    return revoked;
                }
                catch (Exception ex)
                {
                    TL.LogMessageCrLf("RollbackClassFactories", $"Exception revoking an active class factory registration\r\n{ex}");
                    return false;
                }
            };

            bool cleanupSucceeded = ExecuteClassFactoryRollback(
                classFactories,
                suspendClassObjects,
                revokeClassFactory,
                () => classFactories.Clear());

            TL.LogMessage(
                "RollbackClassFactories",
                cleanupSucceeded
                    ? "Class factory rollback completed successfully"
                    : "Fatal class factory rollback failure: one or more registrations remain active or uncertain");

            return cleanupSucceeded;
        }

        internal static bool ExecuteClassFactoryRollback(
            IEnumerable ownedFactories,
            Func<bool> suspendClassObjects,
            Func<object, bool> revokeClassFactory,
            Action clearOwnedFactories)
        {
            try
            {
                suspendClassObjects();
            }
            catch
            {
                // Suspension is best-effort; every revoke must still be attempted.
            }

            bool cleanupSucceeded = true;
            foreach (object factory in ownedFactories)
            {
                try
                {
                    if (!revokeClassFactory(factory)) cleanupSucceeded = false;
                }
                catch
                {
                    cleanupSucceeded = false;
                }
            }

            if (cleanupSucceeded) clearOwnedFactories();
            return cleanupSucceeded;
        }

        /// <summary>
        /// Revoke the class factories
        /// </summary>
        private static bool RevokeClassFactories()
        {
            return RollbackClassFactories();
        }

        #endregion

        #region Command line argument processing

        /// <summary>
        ///Process the command-line arguments returning true to continue execution or false to terminate the application immediately.
        /// </summary>
        /// <param name="args"></param>
        /// <returns></returns>
        private static bool ProcessArguments(string[] args)
        {
            bool returnStatus = true;

            if (args.Length > 0)
            {
                switch (args[0].ToLowerInvariant())
                {
                    case "-embedding":
                        TL.LogMessage("ProcessArguments", $"Started by COM: {args[0]}");
                        startedByCOM = true; // Indicate COM started us and continue
                        returnStatus = true; // Continue on return
                        break;

                    case "-register":
                    case @"/register":
                    case "-regserver": // Emulate VB6
                    case @"/regserver":
                        WriteLocalServerDiagnostic(() => TL?.LogMessage("ProcessArguments", $"Registering drivers: {args[0]}"));
                        Environment.ExitCode = RegisterObjects() ? 0 : 1;
                        returnStatus = false; // Terminate on return
                        break;

                    case "-unregister":
                    case @"/unregister":
                    case "-unregserver": // Emulate VB6
                    case @"/unregserver":
                        WriteLocalServerDiagnostic(() => TL?.LogMessage("ProcessArguments", $"Unregistering drivers: {args[0]}"));
                        Environment.ExitCode = (int)UnregisterObjects(); //Unregister each served object
                        returnStatus = false; // Terminate on return
                        break;

                    default:
                        TL.LogMessage("ProcessArguments", $"Unknown argument: {args[0]}");
                        MessageBox.Show("Unknown argument: " + args[0] + "\nValid are : -register, -unregister and -embedding", "ASCOM.MtsMTS3Telescope.Telescope", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                        break;
                }
            }
            else
            {
                startedByCOM = false;
                TL.LogMessage("ProcessArguments", $"No arguments supplied");
            }

            return returnStatus;
        }

        #endregion

        #region Garbage collection support

        /// <summary>
        /// Start a garbage collection thread that can be cancelled
        /// </summary>
        /// <param name="interval">Frequency of garbage collections</param>
        private static void StartGarbageCollection(int interval)
        {
            // Create the garbage collection object
            TL.LogMessage("StartGarbageCollection", $"Creating garbage collector with interval: {interval} seconds");
            GarbageCollection garbageCollector = new GarbageCollection(interval);

            // Create a cancellation token and start the garbage collection task 
            TL.LogMessage("StartGarbageCollection", $"Starting garbage collector thread");
            GCTokenSource = new CancellationTokenSource();
            GCTask = Task.Factory.StartNew(() => garbageCollector.GCWatch(GCTokenSource.Token), GCTokenSource.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            TL.LogMessage("StartGarbageCollection", $"Garbage collector thread started OK");
        }


        /// <summary>
        /// Stop the garbage collection task by sending it the cancellation token and wait for the task to complete
        /// </summary>
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "VSTHRD002:Avoid problematic synchronous waits", Justification = "The program is ending at this point so the synchronous wait is justified to ensure that it completes.")]
        private static void StopGarbageCollection()
        {
            // Signal the garbage collector thread to stop
            TL.LogMessage("StopGarbageCollection", $"Stopping garbage collector thread");
            GCTokenSource.Cancel();
            GCTask.Wait();
            TL.LogMessage("StopGarbageCollection", $"Garbage collector thread stopped OK");

            // Clean up
            GCTask = null;
            GCTokenSource.Dispose();
            GCTokenSource = null;
        }

        #endregion

        #region kernel32.dll and user32.dll functions

        // Post a Windows Message to a specific thread (identified by its thread id). Used to post a WM_QUIT message to the main thread in order to terminate this application.)
        [DllImport("user32.dll")]
        static extern bool PostThreadMessage(uint idThread, uint Msg, UIntPtr wParam, IntPtr lParam);

        // Obtain the thread id of the calling thread allowing us to post the WM_QUIT message to the main thread.
        [DllImport("kernel32.dll")]
        static extern uint GetCurrentThreadId();

        #endregion
    }
}
