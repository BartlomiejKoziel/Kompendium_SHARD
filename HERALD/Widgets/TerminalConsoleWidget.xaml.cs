using System;
using System.Windows;
using System.Windows.Controls;

namespace HERALD.Widgets
{
    public partial class TerminalConsoleWidget : UserControl
    {
        public event Action<string>? OnCommandSubmitted;

        public TerminalConsoleWidget()
        {
            InitializeComponent();
        }

        public void SetTitle(string title)
        {
            if (!string.IsNullOrEmpty(title))
            {
                TxtConsoleTitle.Text = title;
            }
        }

        public void AppendLog(string log, string sender = "SYSTEM")
        {
            string time = DateTime.Now.ToString("HH:mm:ss");
            TxtTerminalLogs.Text += $"\n> [{time}] [{sender}]: {log}";
            ConsoleScroller.ScrollToEnd();
        }

        private void BtnSend_Click(object sender, RoutedEventArgs e)
        {
            SendCommand();
        }

        private void InputCmd_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                SendCommand();
            }
        }

        private void SendCommand()
        {
            string cmd = InputCmd.Text.Trim();
            if (!string.IsNullOrEmpty(cmd))
            {
                AppendLog(cmd, "GRACZE");
                OnCommandSubmitted?.Invoke(cmd);
                InputCmd.Text = "";
            }
        }
    }
}
