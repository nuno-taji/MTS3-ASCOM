using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Windows;
using MTS3.Core.RapUpProtocol;
using MTS3.Core.StatusProtocol;

namespace MTS3.Ascom.Center
{
    public partial class MainWindow : Window
    {
        private const int RapUpRequestTimeoutMilliseconds = 5000;

        private readonly CenterStatusReceiver receiver;
        private readonly CenterRapUpClient rapUpClient;
        private volatile bool closing;

        public MainWindow()
        {
            InitializeComponent();

            int sessionId;

            using (Process currentProcess = Process.GetCurrentProcess())
            {
                sessionId = currentProcess.SessionId;
            }

            string statusPipeName =
                StatusWireProtocol.CreateStatusPipeName(sessionId);

            string rapUpPipeName =
                RapUpWireProtocol.CreateRapUpPipeName(sessionId);

            receiver = new CenterStatusReceiver(statusPipeName);
            rapUpClient = new CenterRapUpClient(rapUpPipeName);

            receiver.ConnectionChanged += OnConnectionChanged;
            receiver.StatusReceived += OnStatusReceived;
            receiver.Start();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            closing = true;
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
                    DriverValueTextBlock.Text = "Online";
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

            foreach (RapUpIncidentWireRecord incident in incidents)
            {
                text.AppendLine();
                text.AppendLine();

                text.Append(incident.CapturedUtc);
                text.AppendLine();
                text.Append(incident.IssueCode);

                if (!string.IsNullOrWhiteSpace(incident.Detail))
                {
                    text.AppendLine();
                    text.Append(incident.Detail);
                }
            }

            return text.ToString();
        }

        private void SetOfflineDisplay()
        {
            DriverValueTextBlock.Text = "Offline";
            AscomClientsValueTextBlock.Text = "-";
            ComValueTextBlock.Text = "-";
            HardwareValueTextBlock.Text = "-";
            GotoValueTextBlock.Text = "-";
            MoveAxisValueTextBlock.Text = "-";
            MotionValueTextBlock.Text = "-";
        }

        private void ApplyStatus(StatusWireMessage message)
        {
            DriverValueTextBlock.Text = "Online";
            AscomClientsValueTextBlock.Text =
                message.ConnectedAscomClientCount.ToString(
                    CultureInfo.InvariantCulture);
            ComValueTextBlock.Text =
                string.IsNullOrWhiteSpace(message.ConfiguredComPort)
                    ? "-"
                    : message.ConfiguredComPort;
            HardwareValueTextBlock.Text =
                message.CachedHardwareConnected
                    ? "Connected"
                    : "Disconnected";
            GotoValueTextBlock.Text = message.GotoState;
            MoveAxisValueTextBlock.Text = message.MoveAxisState;
            MotionValueTextBlock.Text =
                message.IsCachedMotionActive ? "Active" : "Idle";
        }
    }
}
