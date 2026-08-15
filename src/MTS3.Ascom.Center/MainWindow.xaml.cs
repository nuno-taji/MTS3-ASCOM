using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using MTS3.Core.StatusProtocol;

namespace MTS3.Ascom.Center
{
    public partial class MainWindow : Window
    {
        private readonly CenterStatusReceiver receiver;
        private volatile bool closing;

        public MainWindow()
        {
            InitializeComponent();

            int sessionId;

            using (Process currentProcess = Process.GetCurrentProcess())
            {
                sessionId = currentProcess.SessionId;
            }

            string pipeName =
                StatusWireProtocol.CreateStatusPipeName(sessionId);

            receiver = new CenterStatusReceiver(pipeName);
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
