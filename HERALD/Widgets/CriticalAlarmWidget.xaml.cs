using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HERALD.Models;

namespace HERALD.Widgets;

public partial class CriticalAlarmWidget : UserControl
{
    public event Action? OnAlarmAcknowledged;
    private string _countdownSuffix = "DO KATASTROFY";

    public CriticalAlarmWidget()
    {
        InitializeComponent();
        SetAlarm(false, "", 0);
    }

    public void ApplyStationTexts(StationConfig station)
    {
        if (!string.IsNullOrEmpty(station.Title))
        {
            TxtAlarmHeader.Text = station.Title;
        }
        if (!string.IsNullOrEmpty(station.SystemIdLabel))
        {
            TxtSystemIdNominal.Text = station.SystemIdLabel;
            TxtSystemIdAlarm.Text = station.SystemIdLabel;
        }

        TxtNominalStatus.Text = station.GetText("nominal_status", TxtNominalStatus.Text);
        TxtNominalSubtitle.Text = station.GetText("nominal_subtitle", TxtNominalSubtitle.Text);
        _countdownSuffix = station.GetText("countdown_suffix", _countdownSuffix);
    }

    public void SetAlarm(bool isAlarm, string reason = "", int remainingSeconds = 0)
    {
        if (isAlarm)
        {
            NominalPanel.Visibility = Visibility.Collapsed;
            AlarmPanel.Visibility = Visibility.Visible;

            TxtAlarmReason.Text = string.IsNullOrEmpty(reason) ? "OGÓLNA AWARIA SYSTEMU" : reason;

            int min = remainingSeconds / 60;
            int sec = remainingSeconds % 60;
            TxtAlarmCountdown.Text = $"{min:D2}:{sec:D2} {_countdownSuffix}";
        }
        else
        {
            AlarmPanel.Visibility = Visibility.Collapsed;
            NominalPanel.Visibility = Visibility.Visible;
            SetAcknowledgeState(false);
        }
    }

    public void SetAcknowledgeState(bool isAcknowledged)
    {
        if (isAcknowledged)
        {
            BtnAcknowledge.Content = "✔ PRZYJĘTO - TRWA NAPRAWA";
            BtnAcknowledge.Background = new SolidColorBrush(Color.FromRgb(0, 57, 18));
            BtnAcknowledge.BorderBrush = new SolidColorBrush(Color.FromRgb(89, 250, 126));
            BtnAcknowledge.Foreground = new SolidColorBrush(Color.FromRgb(89, 250, 126));
            BtnAcknowledge.IsEnabled = false;
        }
        else
        {
            BtnAcknowledge.Content = "🚨 PRZYJĄŁEM DO WIADOMOŚCI";
            BtnAcknowledge.Background = new SolidColorBrush(Color.FromRgb(96, 0, 5));
            BtnAcknowledge.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 180, 171));
            BtnAcknowledge.Foreground = new SolidColorBrush(Color.FromRgb(255, 218, 214));
            BtnAcknowledge.IsEnabled = true;
        }
    }

    private void BtnAcknowledge_Click(object sender, RoutedEventArgs e)
    {
        SetAcknowledgeState(true);
        OnAlarmAcknowledged?.Invoke();
    }
}
