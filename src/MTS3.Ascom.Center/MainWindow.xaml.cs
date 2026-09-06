using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using MTS3.Core.FramingProtocol;
using MTS3.Core.LoggingProtocol;
using MTS3.Core.RapUpProtocol;
using MTS3.Core.StatusProtocol;

namespace MTS3.Ascom.Center
{
    public partial class MainWindow : Window
    {
        private const int RapUpRequestTimeoutMilliseconds = 5000;
        private const int LoggingRequestTimeoutMilliseconds = 5000;

        private const int FramingHeartbeatIntervalMilliseconds =
            500;

        private readonly CenterStatusReceiver receiver;
        private readonly CenterRapUpClient rapUpClient;
        private readonly CenterFramingClient framingClient;
        private readonly CenterLoggingClient loggingClient;
        private readonly DispatcherTimer framingHeartbeatTimer;
        private CancellationTokenSource framingStartCancellation;
        private string framingSpeed =
            FramingWireProtocol.SpeedFast;
        private int cameraClockwiseDegrees = 0;
        private Button framingCapturedButton;
        private bool framingPressHeld;
        private bool framingSessionActive;
        private bool framingStopPending;
        private bool framingHeartbeatPending;
        private volatile bool closing;

        public MainWindow()
        {
            InitializeComponent();

            CenterVersionTextBlock.Text =
                GetFooterVersionText();

            LoggingLogFolderTextBlock.Text =
                GetLogFolderText();

            UpdateCurrentThemeText();
            UpdateFramingCameraVisual();
            UpdateFramingSpeedVisual();

            int sessionId;

            using (Process currentProcess = Process.GetCurrentProcess())
            {
                sessionId = currentProcess.SessionId;
            }

            string statusPipeName =
                StatusWireProtocol.CreateStatusPipeName(sessionId);

            string rapUpPipeName =
                RapUpWireProtocol.CreateRapUpPipeName(sessionId);

            string framingPipeName =
                FramingWireProtocol.CreateFramingPipeName(sessionId);

            string loggingPipeName =
                LoggingWireProtocol.CreateLoggingPipeName(sessionId);

            receiver = new CenterStatusReceiver(statusPipeName);
            rapUpClient = new CenterRapUpClient(rapUpPipeName);
            framingClient = new CenterFramingClient(framingPipeName);
            loggingClient = new CenterLoggingClient(loggingPipeName);

            framingHeartbeatTimer =
                new DispatcherTimer
                {
                    Interval =
                        TimeSpan.FromMilliseconds(
                            FramingHeartbeatIntervalMilliseconds)
                };

            framingHeartbeatTimer.Tick +=
                OnFramingHeartbeatTick;

            receiver.ConnectionChanged += OnConnectionChanged;
            receiver.StatusReceived += OnStatusReceived;
            receiver.Start();
        }

        private static string GetFooterVersionText()
        {
            object[] attributes =
                typeof(MainWindow).Assembly.GetCustomAttributes(
                    typeof(System.Reflection.AssemblyInformationalVersionAttribute),
                    false);

            if (attributes.Length == 0)
            {
                return "Version -";
            }

            var informationalVersion =
                (System.Reflection.AssemblyInformationalVersionAttribute)
                    attributes[0];

            return "Version " +
                informationalVersion.InformationalVersion;
        }

        private static string GetLogFolderText()
        {
            object logger = null;

            try
            {
                System.Reflection.Assembly assembly =
                    System.Reflection.Assembly.Load(
                        "ASCOM.Utilities, Version=6.0.0.0, Culture=neutral, PublicKeyToken=565de7938946fba7");

                Type traceLoggerType =
                    assembly.GetType(
                        "ASCOM.Utilities.TraceLogger",
                        true);

                logger =
                    Activator.CreateInstance(
                        traceLoggerType,
                        new object[]
                        {
                            "",
                            "MtsMTS3Telescope.CenterPathProbe"
                        });

                System.Reflection.PropertyInfo enabledProperty =
                    traceLoggerType.GetProperty(
                        "Enabled");

                System.Reflection.PropertyInfo logFilePathProperty =
                    traceLoggerType.GetProperty(
                        "LogFilePath");

                if (
                    enabledProperty == null ||
                    logFilePathProperty == null
                )
                {
                    return "Unavailable";
                }

                enabledProperty.SetValue(
                    logger,
                    false,
                    null);

                string logFilePath =
                    logFilePathProperty.GetValue(
                        logger,
                        null) as string;

                return string.IsNullOrWhiteSpace(
                    logFilePath)
                        ? "Unavailable"
                        : logFilePath;
            }
            catch
            {
                return "Unavailable";
            }
            finally
            {
                IDisposable disposable =
                    logger as IDisposable;

                if (disposable != null)
                {
                    try
                    {
                        disposable.Dispose();
                    }
                    catch
                    {
                        // Log-folder discovery is best-effort and must not block Center startup.
                    }
                }
            }
        }

        internal static void ResolveFramingWireDirection(
            int cameraClockwiseDegrees,
            FramingArrowDirection arrow,
            out string axis,
            out string direction)
        {
            FramingSkyDirection skyDirection =
                FramingDirectionMapper.MapMountSkyDirection(
                    cameraClockwiseDegrees,
                    arrow);

            FramingWireDirectionMapper.MapToWireDirection(
                skyDirection,
                out axis,
                out direction);
        }

        internal static int NextFramingCameraClockwiseDegrees(
            int current)
        {
            switch (current)
            {
                case 0:
                    return 90;

                case 90:
                    return 180;

                case 180:
                    return 270;

                case 270:
                    return 0;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(current));
            }
        }

        private void UpdateFramingCameraVisual()
        {
            FramingCameraRotateTransform.Angle =
                cameraClockwiseDegrees;
        }

        private void UpdateCurrentThemeText()
        {
            if (!(Application.Current is App app))
            {
                CurrentThemeTextBlock.Text =
                    "-";

                return;
            }

            CurrentThemeTextBlock.Text =
                GetThemeDisplayName(
                    app.CurrentTheme);
        }

        private void OnFramingCameraClick(
            object sender,
            RoutedEventArgs e)
        {
            if (
                framingPressHeld ||
                framingSessionActive ||
                framingStopPending ||
                framingStartCancellation != null)
            {
                return;
            }

            cameraClockwiseDegrees =
                NextFramingCameraClockwiseDegrees(
                    cameraClockwiseDegrees);

            UpdateFramingCameraVisual();
        }
        private void OnFramingSpeedClick(
            object sender,
            RoutedEventArgs e)
        {
            if (
                framingPressHeld ||
                framingSessionActive ||
                framingStopPending ||
                framingStartCancellation != null)
            {
                return;
            }

            if (!(sender is Button button))
            {
                return;
            }

            string speed =
                button.Tag as string;

            if (
                speed != FramingWireProtocol.SpeedFine &&
                speed != FramingWireProtocol.SpeedFast)
            {
                return;
            }

            framingSpeed =
                speed;

            UpdateFramingSpeedVisual();
        }

        private void UpdateFramingSpeedVisual()
        {
            ApplyFramingSpeedButtonVisual(
                FramingFineSpeedButton,
                framingSpeed ==
                    FramingWireProtocol.SpeedFine);

            ApplyFramingSpeedButtonVisual(
                FramingFastSpeedButton,
                framingSpeed ==
                    FramingWireProtocol.SpeedFast);
        }

        private static void ApplyFramingSpeedButtonVisual(
            Button button,
            bool selected)
        {
            button.FontWeight =
                selected
                    ? FontWeights.SemiBold
                    : FontWeights.Normal;

            button.BorderThickness =
                selected
                    ? new Thickness(2)
                    : new Thickness(1);

            button.Opacity =
                selected
                    ? 1.0
                    : 0.68;
        }

        private async void OnCenterSettingsClick(
            object sender,
            RoutedEventArgs e)
        {
            if (closing)
            {
                return;
            }

            bool opening =
                !CenterSettingsPopup.IsOpen;

            CenterSettingsPopup.IsOpen =
                opening;

            if (!opening)
            {
                return;
            }

            await RefreshLoggingLevelAsync();
        }

        private async System.Threading.Tasks.Task
            RefreshLoggingLevelAsync()
        {
            if (closing)
            {
                return;
            }

            CurrentLoggingTextBlock.Text =
                "-";

            try
            {
                using (var cancellation =
                    new CancellationTokenSource())
                {
                    cancellation.CancelAfter(
                        LoggingRequestTimeoutMilliseconds);

                    LoggingLevel currentLevel =
                        await loggingClient.GetAsync(
                            cancellation.Token);

                    if (closing)
                    {
                        return;
                    }

                    CurrentLoggingTextBlock.Text =
                        currentLevel.ToString();
                }
            }
            catch
            {
                if (!closing)
                {
                    CurrentLoggingTextBlock.Text =
                        "-";
                }
            }
        }

        private async void OnLoggingButtonClick(
            object sender,
            RoutedEventArgs e)
        {
            if (closing)
            {
                return;
            }

            if (!(sender is Button button))
            {
                CurrentLoggingTextBlock.Text =
                    "-";

                return;
            }

            string levelName =
                button.Tag as string;

            LoggingLevel requestedLevel;

            if (
                string.IsNullOrWhiteSpace(levelName) ||
                !Enum.TryParse(
                    levelName,
                    false,
                    out requestedLevel) ||
                !Enum.IsDefined(
                    typeof(LoggingLevel),
                    requestedLevel))
            {
                CurrentLoggingTextBlock.Text =
                    "-";

                return;
            }

            CurrentLoggingTextBlock.Text =
                "-";

            try
            {
                using (var cancellation =
                    new CancellationTokenSource())
                {
                    cancellation.CancelAfter(
                        LoggingRequestTimeoutMilliseconds);

                    LoggingLevel appliedLevel =
                        await loggingClient.SetAsync(
                            requestedLevel,
                            cancellation.Token);

                    if (closing)
                    {
                        return;
                    }

                    CurrentLoggingTextBlock.Text =
                        appliedLevel.ToString();
                }
            }
            catch
            {
                if (!closing)
                {
                    CurrentLoggingTextBlock.Text =
                        "-";
                }
            }
        }

        private void OnStatusDiagnosticsClick(
            object sender,
            RoutedEventArgs e)
        {
            StatusDiagnosticsPopup.IsOpen =
                !StatusDiagnosticsPopup.IsOpen;
        }

        private void OnFramingHelpClick(
            object sender,
            RoutedEventArgs e)
        {
            FramingHelpPopup.IsOpen =
                !FramingHelpPopup.IsOpen;
        }

        private void OnThemeButtonClick(
            object sender,
            RoutedEventArgs e)
        {
            if (!(Application.Current is App app))
            {
                return;
            }

            if (!(sender is Button button))
            {
                return;
            }

            string themeName =
                button.Tag as string;

            CenterTheme theme;

            if (
                string.IsNullOrWhiteSpace(themeName) ||
                !Enum.TryParse(
                    themeName,
                    false,
                    out theme) ||
                !Enum.IsDefined(
                    typeof(CenterTheme),
                    theme))
            {
                UpdateCurrentThemeText();
                return;
            }

            app.ApplyTheme(theme);
            UpdateCurrentThemeText();
        }

        private static string GetThemeDisplayName(
            CenterTheme theme)
        {
            return
                theme == CenterTheme.DeepTeal
                    ? "Deep Teal"
                    : theme.ToString();
        }
        internal static bool ShouldEndFramingPressForWindowSafety(
            bool deactivated,
            bool minimized)
        {
            return
                deactivated ||
                minimized;
        }

        protected override async void OnDeactivated(EventArgs e)
        {
            base.OnDeactivated(e);

            if (closing)
            {
                return;
            }

            if (ShouldEndFramingPressForWindowSafety(
                    true,
                    false))
            {
                await EndFramingPressAsync();
            }
        }

        protected override async void OnStateChanged(EventArgs e)
        {
            base.OnStateChanged(e);

            if (closing)
            {
                return;
            }

            if (!ShouldEndFramingPressForWindowSafety(
                    false,
                    WindowState ==
                        System.Windows.WindowState.Minimized))
            {
                return;
            }

            await EndFramingPressAsync();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            closing = true;
            framingPressHeld = false;

            StopFramingHeartbeat();

            framingHeartbeatTimer.Tick -=
                OnFramingHeartbeatTick;

            CancellationTokenSource pendingStart =
                framingStartCancellation;

            if (pendingStart != null)
            {
                try
                {
                    pendingStart.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // The START continuation already finished cleanup.
                }
            }

            framingClient.Dispose();

            receiver.ConnectionChanged -= OnConnectionChanged;
            receiver.StatusReceived -= OnStatusReceived;
            receiver.Dispose();

            base.OnClosing(e);
        }

        private void OnConnectionChanged(bool connected)
        {
            if (closing)
            {
                return;
            }

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (closing)
                {
                    return;
                }

                if (connected)
                {
                    UpdateStatusCardDisplay(
                        true,
                        null);
                }
                else
                {
                    SetOfflineDisplay();
                }
            }));
        }

        private void OnStatusReceived(StatusWireMessage message)
        {
            if (closing)
            {
                return;
            }

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (closing)
                {
                    return;
                }

                ApplyStatus(message);
            }));
        }

        private async void OnFramingPreviewMouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            e.Handled = true;

            if (closing ||
                framingPressHeld ||
                framingSessionActive ||
                framingStopPending ||
                framingStartCancellation != null)
            {
                return;
            }

            if (!(sender is Button pressedButton))
            {
                return;
            }

            string arrowName =
                pressedButton.Tag as string;

            FramingArrowDirection arrow;

            if (
                string.IsNullOrWhiteSpace(arrowName) ||
                !Enum.TryParse(
                    arrowName,
                    false,
                    out arrow) ||
                !Enum.IsDefined(
                    typeof(FramingArrowDirection),
                    arrow))
            {
                return;
            }

            string axis;
            string direction;

            ResolveFramingWireDirection(
                cameraClockwiseDegrees,
                arrow,
                out axis,
                out direction);

            if (!pressedButton.CaptureMouse())
            {
                return;
            }

            framingCapturedButton =
                pressedButton;

            framingPressHeld = true;

            var cancellation =
                new CancellationTokenSource();

            framingStartCancellation =
                cancellation;

            try
            {
                bool started;

                started =
                    await framingClient.TryStartSessionAsync(
                        axis,
                        direction,
                        framingSpeed,
                        cancellation.Token);

                if (!started)
                {
                    framingPressHeld = false;
                    ReleaseFramingMouseCapture();
                    return;
                }

                framingSessionActive = true;

                if (!framingPressHeld ||
                    closing)
                {
                    await StopFramingSessionAsync();
                }
                else
                {
                    StartFramingHeartbeat();
                }
            }
            catch
            {
                // The sender owns uncertain pipe cleanup.
                // Failed or cancelled START is never retried here.
            }
            finally
            {
                if (ReferenceEquals(
                        framingStartCancellation,
                        cancellation))
                {
                    framingStartCancellation =
                        null;
                }

                cancellation.Dispose();

                if (!framingSessionActive)
                {
                    framingPressHeld = false;
                    ReleaseFramingMouseCapture();
                }
            }
        }

        private async void OnFramingPreviewMouseLeftButtonUp(
            object sender,
            MouseButtonEventArgs e)
        {
            e.Handled = true;

            await EndFramingPressAsync();
        }

        private async void OnFramingLostMouseCapture(
            object sender,
            MouseEventArgs e)
        {
            if (!framingPressHeld)
            {
                return;
            }

            await EndFramingPressAsync();
        }

        private async System.Threading.Tasks.Task
            EndFramingPressAsync()
        {
            if (!framingPressHeld &&
                framingStartCancellation == null &&
                !framingSessionActive)
            {
                return;
            }

            framingPressHeld = false;

            StopFramingHeartbeat();

            CancellationTokenSource pendingStart =
                framingStartCancellation;

            if (pendingStart != null)
            {
                try
                {
                    pendingStart.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // The START continuation already finished cleanup.
                }
            }

            ReleaseFramingMouseCapture();

            if (framingSessionActive)
            {
                await StopFramingSessionAsync();
            }
        }

        private async System.Threading.Tasks.Task
            StopFramingSessionAsync()
        {
            if (!framingSessionActive ||
                framingStopPending)
            {
                return;
            }

            StopFramingHeartbeat();

            framingStopPending = true;

            try
            {
                await framingClient.TryStopSessionAsync(
                    CancellationToken.None);
            }
            catch
            {
                // The sender closes an uncertain session.
                // No automatic retry is permitted.
            }
            finally
            {
                framingSessionActive = false;
                framingStopPending = false;
            }
        }

        private void StartFramingHeartbeat()
        {
            if (closing ||
                !framingPressHeld ||
                !framingSessionActive ||
                framingStopPending)
            {
                return;
            }

            if (!framingHeartbeatTimer.IsEnabled)
            {
                framingHeartbeatTimer.Start();
            }
        }

        private void StopFramingHeartbeat()
        {
            if (framingHeartbeatTimer.IsEnabled)
            {
                framingHeartbeatTimer.Stop();
            }
        }

        private async void OnFramingHeartbeatTick(
            object sender,
            EventArgs e)
        {
            if (framingHeartbeatPending ||
                closing ||
                !framingPressHeld ||
                !framingSessionActive ||
                framingStopPending)
            {
                return;
            }

            framingHeartbeatPending = true;

            try
            {
                bool sent =
                    await framingClient.TrySendHeartbeatAsync(
                        CancellationToken.None);

                if (!sent)
                {
                    EndFramingPressAfterHeartbeatFailure();
                }
            }
            catch
            {
                // Heartbeat failure ends this Press.
                // No retry or reconnect is permitted.
                EndFramingPressAfterHeartbeatFailure();
            }
            finally
            {
                framingHeartbeatPending = false;
            }
        }

        private void EndFramingPressAfterHeartbeatFailure()
        {
            framingPressHeld = false;
            StopFramingHeartbeat();
            framingSessionActive = false;
            ReleaseFramingMouseCapture();
        }

        private void ReleaseFramingMouseCapture()
        {
            Button capturedButton =
                framingCapturedButton;

            framingCapturedButton =
                null;

            if (capturedButton != null &&
                capturedButton.IsMouseCaptured)
            {
                capturedButton.ReleaseMouseCapture();
            }
        }
        private async void OnRapUpRefreshClick(
            object sender,
            RoutedEventArgs e)
        {
            if (closing)
            {
                return;
            }

            RapUpRefreshButton.IsEnabled = false;
            RapUpResultTextBox.Text = "Loading...";

            try
            {
                using (var cancellation =
                    new CancellationTokenSource())
                {
                    cancellation.CancelAfter(
                        RapUpRequestTimeoutMilliseconds);

                    RapUpSnapshotResponseWireMessage response =
                        await rapUpClient.RequestSnapshotAsync(
                            cancellation.Token);

                    if (closing)
                    {
                        return;
                    }

                    RapUpResultTextBox.Text =
                        FormatRapUpSnapshot(response);
                }
            }
            catch
            {
                if (!closing)
                {
                    RapUpResultTextBox.Text =
                        "Incident Report unavailable.";
                }
            }
            finally
            {
                if (!closing)
                {
                    RapUpRefreshButton.IsEnabled = true;
                }
            }
        }

        internal static string FormatRapUpSnapshot(
            RapUpSnapshotResponseWireMessage response)
        {
            if (response == null)
            {
                throw new ArgumentNullException(nameof(response));
            }

            RapUpIncidentWireRecord[] incidents =
                response.Incidents ??
                Array.Empty<RapUpIncidentWireRecord>();

            var text = new StringBuilder();

            text.Append("Incidents: ");
            text.Append(
                incidents.Length.ToString(
                    CultureInfo.InvariantCulture));

            if (incidents.Length == 0)
            {
                text.AppendLine();
                text.AppendLine();
                text.Append("No incidents.");

                return text.ToString();
            }

            for (int index = 0; index < incidents.Length; index++)
            {
                RapUpIncidentWireRecord incident = incidents[index];

                text.AppendLine();
                text.AppendLine();

                text.Append("Incident ");
                text.Append(
                    (index + 1).ToString(
                        CultureInfo.InvariantCulture));
                text.AppendLine();

                text.Append("Time: ");
                text.Append(
                    FormatIncidentLocalTime(incident.CapturedUtc));
                text.AppendLine();

                AppendIncidentIssueText(
                    text,
                    incident.IssueCode);

                if (!string.IsNullOrWhiteSpace(incident.Detail))
                {
                    text.AppendLine();
                    AppendIncidentSafetyText(
                        text,
                        incident.Detail);
                }

                AppendIncidentHistoricalDiagnostics(
                    text,
                    incident);
            }

            return text.ToString();
        }

        private static string FormatIncidentLocalTime(
            string capturedUtc)
        {
            DateTimeOffset captured =
                DateTimeOffset.Parse(
                    capturedUtc,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind);

            return captured
                .ToLocalTime()
                .ToString(
                    "yyyy-MM-dd HH:mm:ss",
                    CultureInfo.InvariantCulture);
        }

        private static void AppendIncidentIssueText(
            StringBuilder text,
            string issueCode)
        {
            if (string.Equals(
                issueCode,
                "GotoStartFailedOrUncertain",
                StringComparison.Ordinal))
            {
                text.AppendLine(
                    "A problem occurred while starting GOTO.");
                text.Append(
                    "The mount's motion state could not be confirmed.");
                return;
            }

            if (string.Equals(
                issueCode,
                "MoveAxisStartFailedOrUncertain",
                StringComparison.Ordinal))
            {
                text.AppendLine(
                    "A problem occurred while starting manual movement.");
                text.Append(
                    "The mount's motion state could not be confirmed.");
                return;
            }

            text.Append(
                "A mount-control incident was recorded.");
        }

        private static void AppendIncidentSafetyText(
            StringBuilder text,
            string detail)
        {
            if (string.Equals(
                detail,
                "SafetyStopCommandSent",
                StringComparison.Ordinal))
            {
                text.Append(
                    "A stop command was sent as a safety measure.");
                return;
            }

            if (string.Equals(
                detail,
                "SafetyStopCommandFailed",
                StringComparison.Ordinal))
            {
                text.AppendLine(
                    "A stop command could not be sent.");
                text.Append(
                    "Check the mount before continuing.");
                return;
            }

            text.Append(
                "Additional safety information was recorded.");
        }


        private static void AppendIncidentHistoricalDiagnostics(
            StringBuilder text,
            RapUpIncidentWireRecord incident)
        {
            RapUpStatusSnapshotWireRecord status =
                incident.StatusAtIncident;

            RapUpEventContextWireRecord[] beforeIncident =
                incident.BeforeIncident ??
                Array.Empty<RapUpEventContextWireRecord>();

            RapUpEventContextWireRecord[] afterIncident =
                incident.AfterIncident ??
                Array.Empty<RapUpEventContextWireRecord>();

            if (status == null &&
                beforeIncident.Length == 0 &&
                afterIncident.Length == 0)
            {
                return;
            }

            if (status != null)
            {
                text.AppendLine();
                text.AppendLine();
                text.AppendLine("Status at incident:");

                text.Append("  Clients: ");
                text.Append(
                    status.ConnectedAscomClientCount.ToString(
                        CultureInfo.InvariantCulture));
                text.AppendLine();

                text.Append("  COM: ");
                text.Append(
                    string.IsNullOrWhiteSpace(
                        status.ConfiguredComPort)
                        ? "-"
                        : status.ConfiguredComPort);
                text.AppendLine();

                text.Append("  Hardware: ");
                text.Append(
                    status.CachedHardwareConnected
                        ? "Connected"
                        : "Disconnected");
                text.AppendLine();

                text.Append("  GOTO: ");
                text.Append(status.GotoState);
                text.AppendLine();

                text.Append("  MoveAxis: ");
                text.Append(status.MoveAxisState);
                text.AppendLine();

                text.Append("  Motion active: ");
                text.Append(
                    status.IsCachedMotionActive
                        ? "Yes"
                        : "No");
            }

            if (beforeIncident.Length != 0)
            {
                text.AppendLine();
                text.AppendLine();
                text.AppendLine("Before incident:");

                AppendIncidentEventContexts(
                    text,
                    beforeIncident);
            }

            if (afterIncident.Length != 0)
            {
                text.AppendLine();
                text.AppendLine();
                text.AppendLine("After incident:");

                AppendIncidentEventContexts(
                    text,
                    afterIncident);
            }
        }

        private static void AppendIncidentEventContexts(
            StringBuilder text,
            RapUpEventContextWireRecord[] contexts)
        {
            for (int index = 0;
                 index < contexts.Length;
                 index++)
            {
                RapUpEventContextWireRecord context =
                    contexts[index];

                text.Append("  ");
                text.Append(
                    FormatIncidentLocalTime(
                        context.CapturedUtc));
                text.Append(" | ");
                text.Append(
                    string.IsNullOrWhiteSpace(context.Category)
                        ? "-"
                        : context.Category);
                text.Append(" | ");
                text.Append(
                    string.IsNullOrWhiteSpace(context.Code)
                        ? "-"
                        : context.Code);

                if (!string.IsNullOrWhiteSpace(context.Detail))
                {
                    text.Append(" | ");
                    text.Append(context.Detail);
                }

                if (index + 1 < contexts.Length)
                {
                    text.AppendLine();
                }
            }
        }

        private void UpdateStatusCardDisplay(
            bool statusPipeOnline,
            StatusWireMessage message)
        {
            string severity =
                ClassifyStatusCardSeverity(
                    statusPipeOnline,
                    message);
            StatusCardSeverityTextBlock.Text =
                FormatStatusCardSeverityLabel(
                    severity);

            StatusCardSeverityIconTextBlock.Text =
                FormatStatusCardSeverityIcon(
                    severity);

            UpdateStatusDiagnosticsVisual(
                StatusCardSeverityTextBlock.Text);

            if (!statusPipeOnline ||
                message == null)
            {
                StatusCardClientsTextBlock.Text = "-";
                StatusCardCommunicationTextBlock.Text = "-";
                StatusCardMotionTextBlock.Text = "-";
                return;
            }

            StatusCardClientsTextBlock.Text =
                message.ConnectedAscomClientCount.ToString(
                    CultureInfo.InvariantCulture);

            StatusCardMotionTextBlock.Text =
                FormatPublicMotion(message.PublicMotion);

            string communicationStatus =
                FormatCommunicationStatus(
                    message.CommunicationSynchronized);

            StatusCardCommunicationTextBlock.Text =
                communicationStatus;
        }

        private void UpdateStatusDiagnosticsVisual(
            string severityLabel)
        {
            bool isOk =
                string.Equals(
                    severityLabel,
                    "OK",
                    StringComparison.Ordinal);

            bool isWarning =
                string.Equals(
                    severityLabel,
                    "Warning",
                    StringComparison.Ordinal);

            bool isError =
                string.Equals(
                    severityLabel,
                    "Error",
                    StringComparison.Ordinal);

            StatusDiagnosticsOkIconGrid.Visibility =
                isOk
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            StatusDiagnosticsWarningIconGrid.Visibility =
                isWarning
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            StatusDiagnosticsErrorIconGrid.Visibility =
                isError
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            StatusDiagnosticsButton.ToolTip =
                "Diagnostics: " + severityLabel;
        }
        private static string FormatCommunicationStatus(
            bool? synchronized)
        {
            if (synchronized == true)
            {
                return "OK";
            }

            if (synchronized == false)
            {
                return "Error";
            }

            return "-";
        }
        private static string FormatStatusCardSeverityIcon(
            string severity)
        {
            switch (severity)
            {
                case "Normal":
                    return "✓";

                case "Error":
                    return "×";

                case "Warning":
                default:
                    return "⚠";
            }
        }

        private static string FormatStatusCardSeverityLabel(
            string severity)
        {
            switch (severity)
            {
                case "Normal":
                    return "OK";

                case "Error":
                    return "Error";

                case "Warning":
                default:
                    return "Warning";
            }
        }
        private static string ClassifyStatusCardSeverity(
            bool statusPipeOnline,
            StatusWireMessage message)
        {
            if (!statusPipeOnline ||
                message == null)
            {
                return "Warning";
            }

            if (string.IsNullOrWhiteSpace(
                    message.ConfiguredComPort))
            {
                return "Warning";
            }

            if (!message.CachedHardwareConnected)
            {
                return
                    message.ConnectedAscomClientCount == 0
                        ? "Normal"
                        : "Error";
            }

            if (message.CommunicationSynchronized == false)
            {
                return "Error";
            }

            if (message.CommunicationSynchronized != true)
            {
                return "Warning";
            }

            switch (message.PublicMotion)
            {
                case StatusWireProtocol.PublicMotionTracking:
                case StatusWireProtocol.PublicMotionGoto:
                case StatusWireProtocol.PublicMotionManualSlew:
                case StatusWireProtocol.PublicMotionFraming:
                case StatusWireProtocol.PublicMotionStopping:
                    return "Normal";

                case StatusWireProtocol.PublicMotionUnknown:
                default:
                    return "Warning";
            }
        }
        private static string FormatPublicMotion(
            string motion)
        {
            switch (motion)
            {
                case StatusWireProtocol.PublicMotionTracking:
                    return "Tracking";

                case StatusWireProtocol.PublicMotionGoto:
                    return "Slewing";

                case StatusWireProtocol.PublicMotionManualSlew:
                    return "Slewing";

                case StatusWireProtocol.PublicMotionFraming:
                    return "Framing";

                case StatusWireProtocol.PublicMotionStopping:
                    return "Stopping";

                case StatusWireProtocol.PublicMotionUnknown:
                default:
                    return "-";
            }
        }
        private void SetOfflineDisplay()
        {
            UpdateStatusCardDisplay(
                false,
                null);
        }
        private void ApplyStatus(
            StatusWireMessage message)
        {
            UpdateStatusCardDisplay(
                true,
                message);
        }
    }
}
