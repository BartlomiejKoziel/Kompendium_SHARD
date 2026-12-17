using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HERALD.Models;

namespace HERALD.Widgets
{

    public partial class PowerGridWidget : UserControl, IWidget
    {

        public string StationId { get; set; } = "MODULE_03_SW";

        private readonly SolidColorBrush _activeBrush = new SolidColorBrush(Color.FromRgb(0, 230, 118));
        private readonly SolidColorBrush _inactiveBrush = new SolidColorBrush(Color.FromRgb(38, 50, 56));
        private readonly SolidColorBrush _alertBorderBrush = new SolidColorBrush(Color.FromRgb(255, 23, 68));
        private readonly SolidColorBrush _normalBorderBrush = new SolidColorBrush(Color.FromRgb(0, 229, 255));
        private readonly SolidColorBrush _targetBorderBrush = new SolidColorBrush(Color.FromRgb(255, 214, 0));
        private readonly SolidColorBrush _destroyedBrush = new SolidColorBrush(Color.FromRgb(100, 100, 100));
        private bool _isDestroyed;

        private string _railsWait = "Oczekiwanie na odczyt szyn...";
        private string _railsLive = "Szyny: {a} {b} {c} {d} {e} {f}";
        private string _statusOnline = "ONLINE";
        private string _statusAlarm = "AWARIA";
        private string _statusSolved = "STABILNY";
        private string _statusDestroyed = "ODCIĘTY";
        private string _destroyedHeader = "PODSYSTEM ZNISZCZONY";
        private string _destroyedDetail = "Szyny odcięte. Brak zasilania stacji.";

        public PowerGridWidget()
        {

            InitializeComponent();
        }

        public void ApplyStationTexts(StationConfig station)
        {
            if (!string.IsNullOrEmpty(station.Title))
            {
                TxtTitle.Text = station.Title;
            }

            TxtRailsLabel.Text = station.GetText("rails_label", TxtRailsLabel.Text);
            _railsWait = station.GetText("rails_wait", _railsWait);
            _railsLive = station.GetText("rails_live", _railsLive);
            _statusOnline = station.GetText("status_online", _statusOnline);
            _statusAlarm = station.GetText("status_alarm", _statusAlarm);
            _statusSolved = station.GetText("status_solved", _statusSolved);
            _statusDestroyed = station.GetText("status_destroyed", _statusDestroyed);
            _destroyedHeader = station.GetText("destroyed_header", _destroyedHeader);
            _destroyedDetail = station.GetText("destroyed_detail", _destroyedDetail);

            if (!_isDestroyed)
            {
                TxtStatus.Text = _statusOnline;
            }
        }

        public void UpdateTelemetry(string payload)
        {
            if (_isDestroyed)
            {
                return;
            }

            if (payload.StartsWith("SW:") && payload.Length >= 9)
            {
                string bits = payload.Substring(3, 6);
                Sw1.Background = bits[0] == '1' ? _activeBrush : _inactiveBrush;
                Sw2.Background = bits[1] == '1' ? _activeBrush : _inactiveBrush;
                Sw3.Background = bits[2] == '1' ? _activeBrush : _inactiveBrush;
                Sw4.Background = bits[3] == '1' ? _activeBrush : _inactiveBrush;
                Sw5.Background = bits[4] == '1' ? _activeBrush : _inactiveBrush;
                Sw6.Background = bits[5] == '1' ? _activeBrush : _inactiveBrush;
            }
            else if (payload == "SOLVED")
            {
                TxtStatus.Text = _statusSolved;
                TxtStatus.Foreground = _activeBrush;
            }
        }

        public void SetEnergyLevel(double percentage)   //nieużywane
        {
        }

        public void SetIncidentState(bool isBroken, string alertTitle, string alertMessage, int remainingSeconds)
        {
            if (_isDestroyed)
            {
                return;
            }
            if (isBroken)
            {
                WidgetBorder.BorderBrush = _alertBorderBrush;
                TxtStatus.Text = _statusAlarm;
                TxtStatus.Foreground = _alertBorderBrush;

                AlertBanner.Visibility = Visibility.Visible;
                AlertBanner.Background = new SolidColorBrush(Color.FromRgb(213, 0, 0));
                TxtAlertHeader.Text = $"🚨 {alertTitle}";
                TxtAlertDetails.Text = alertMessage;

                TimeSpan t = TimeSpan.FromSeconds(remainingSeconds);
                TxtTimer.Text = $"{t.Minutes:D2}:{t.Seconds:D2}";

                double energyLeft = (remainingSeconds / 600.0) * 100.0;
                SetEnergyLevel(energyLeft);
            }
            else
            {
                ResetWidget();
            }
        }

        public void SetActiveTargetState(bool isActive, string taskDescription)
        {
            if (_isDestroyed)
            {
                return;
            }
            if (isActive)
            {
                WidgetBorder.BorderBrush = _targetBorderBrush;
                TxtStatus.Text = "AKTYWNY CEL";
                TxtStatus.Foreground = _targetBorderBrush;

                AlertBanner.Visibility = Visibility.Visible;
                AlertBanner.Background = new SolidColorBrush(Color.FromRgb(255, 143, 0));
                TxtAlertHeader.Text = "🎯 WYMAGANA KALIBRACJA WĘZŁA";
                TxtAlertDetails.Text = taskDescription;
                TxtTimer.Text = "CEL";
            }
            else
            {
                ResetWidget();
            }
        }

        public void ResetWidget()
        {
            if (_isDestroyed)
            {
                return;
            }
            WidgetBorder.BorderBrush = _normalBorderBrush;
            TxtStatus.Text = _statusOnline;
            TxtStatus.Foreground = _activeBrush;
            AlertBanner.Visibility = Visibility.Collapsed;
        }

        public void SetDestroyed()
        {
            _isDestroyed = true;
            WidgetBorder.BorderBrush = _destroyedBrush;
            TxtStatus.Text = _statusDestroyed;
            TxtStatus.Foreground = _destroyedBrush;
            AlertBanner.Visibility = Visibility.Visible;
            AlertBanner.Background = new SolidColorBrush(Color.FromRgb(40, 40, 40));
            TxtAlertHeader.Text = _destroyedHeader;
            TxtAlertDetails.Text = _destroyedDetail;
            TxtTimer.Text = "0% HP";
            SetEnergyLevel(0.0);
        }
    }
}
