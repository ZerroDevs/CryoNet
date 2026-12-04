using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CryoNet.Models;

namespace CryoNet.Views
{
    public enum BlockerPromptDecision
    {
        Dismiss,
        Allow,
        Deny
    }

    public partial class BlockerPromptWindow : Window
    {
        public BlockerPromptDecision Decision { get; private set; } = BlockerPromptDecision.Dismiss;
        public NetZone SelectedZone { get; private set; } = NetZone.Any;
        public bool IsTemporary => ChkTemporary.IsChecked == true;

        public BlockerPromptWindow(ConnectionDetailItem conn)
        {
            InitializeComponent();
            TxtAppName.Text = conn.AppName;
            TxtExePath.Text = conn.ExePath;
            TxtRemote.Text = $"{conn.RemoteAddr}:{conn.RemotePort}";
            TxtHostPort.Text = string.IsNullOrEmpty(conn.RemoteHost)
                ? conn.PortDescription
                : $"{conn.RemoteHost} ({conn.PortDescription})";
            TxtProtoZone.Text = $"{conn.Protocol} · {conn.Zone}";
            CmbZone.SelectedIndex = 0;
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        }

        private void CaptureZone()
        {
            string tag = (CmbZone.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Any";
            SelectedZone = Enum.TryParse<NetZone>(tag, out var z) ? z : NetZone.Any;
        }

        private void BtnAllow_Click(object sender, RoutedEventArgs e)
        {
            CaptureZone();
            Decision = BlockerPromptDecision.Allow;
            Close();
        }

        private void BtnDeny_Click(object sender, RoutedEventArgs e)
        {
            CaptureZone();
            Decision = BlockerPromptDecision.Deny;
            Close();
        }

        private void BtnDismiss_Click(object sender, RoutedEventArgs e)
        {
            Decision = BlockerPromptDecision.Dismiss;
            Close();
        }
    }
}
