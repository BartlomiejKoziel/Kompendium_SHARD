using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using HERALD.Models;

namespace HERALD.Widgets;

public partial class TopVitalsWidget : UserControl
{
    private readonly SolidColorBrush _greenBrush = new(Color.FromRgb(89, 250, 126));
    private readonly SolidColorBrush _yellowBrush = new(Color.FromRgb(255, 214, 0));
    private readonly SolidColorBrush _redBrush = new(Color.FromRgb(255, 180, 171));
    private readonly SolidColorBrush _destroyedBrush = new(Color.FromRgb(100, 100, 100));

    private readonly string[] _stationIds = new string[3];
    private int _hp1 = 100, _hp2 = 100, _hp3 = 100;
    private bool _alarm1 = false, _alarm2 = false, _alarm3 = false;
    private int _hullFloor = -1;
    private int _subFloor = -1;
    private string _drainStation = "";

    public TopVitalsWidget()
    {
        InitializeComponent();
    }

    public void ApplySubsystemBars(List<SubsystemBarConfig> bars)
    {
        string label1 = bars.Count > 0 ? bars[0].Label : "";
        string label2 = bars.Count > 1 ? bars[1].Label : "";
        string label3 = bars.Count > 2 ? bars[2].Label : "";
        SetLabels(label1, label2, label3);

        for (int i = 0; i < 3; i++)
        {
            if (i < bars.Count)
            {
                _stationIds[i] = bars[i].StationId;
                SetSubsystemHpBySlot(i + 1, bars[i].InitialHp);
            }
            else
            {
                _stationIds[i] = string.Empty;
                SetSubsystemHpBySlot(i + 1, 0);
            }
        }
    }

    public void SetSubsystemHp(string stationId, int percent)
    {
        int slot = SlotForStation(stationId);
        if (slot > 0)
        {
            SetSubsystemHpBySlot(slot, percent);
        }
    }

    public void SetSubsystemIncident(string stationId, bool isAlarm)
    {
        int slot = SlotForStation(stationId);
        if (slot > 0)
        {
            SetSubsystemIncidentBySlot(slot, isAlarm);
        }
    }

    public void SetLabels(string sub1, string sub2, string sub3)
    {
        if (!string.IsNullOrEmpty(sub1)) TxtO2Label.Text = sub1;
        if (!string.IsNullOrEmpty(sub2)) TxtPowerLabel.Text = sub2;
        if (!string.IsNullOrEmpty(sub3)) TxtPropulsionLabel.Text = sub3;
    }

    public void SetHullLabel(string label)
    {
        if (!string.IsNullOrEmpty(label))
        {
            TxtHullLabel.Text = label;
        }
    }

    public void SetHullHp(int percent)
    {
        percent = Math.Clamp(percent, 0, 100);
        PbHullHp.Value = percent;
        TxtHullHp.Text = $"{percent}%";

        if (percent <= 25)
        {
            PbHullHp.Foreground = _redBrush;
            TxtHullHp.Foreground = _redBrush;
        }
        else if (percent <= 50)
        {
            PbHullHp.Foreground = _yellowBrush;
            TxtHullHp.Foreground = _yellowBrush;
        }
        else
        {
            PbHullHp.Foreground = _greenBrush;
            TxtHullHp.Foreground = _greenBrush;
        }
    }

    private int SlotForStation(string stationId)
    {
        for (int i = 0; i < 3; i++)
        {
            if (_stationIds[i] == stationId)
            {
                return i + 1;
            }
        }
        return 0;
    }

    private void SetSubsystemHpBySlot(int subsystemIndex, int percent)
    {
        percent = Math.Clamp(percent, 0, 100);

        switch (subsystemIndex)
        {
            case 1:
                _hp1 = percent;
                PbO2.Value = percent;
                TxtO2Percent.Text = percent == 0 ? "ODCIĘTY" : $"{percent}%";
                UpdateCardVisuals(BorderO2, TxtO2Icon, TxtO2Label, TxtO2Percent, PbO2, _hp1, _alarm1);
                break;
            case 2:
                _hp2 = percent;
                PbPower.Value = percent;
                TxtPowerPercent.Text = percent == 0 ? "ODCIĘTY" : $"{percent}%";
                UpdateCardVisuals(BorderPower, TxtPowerIcon, TxtPowerLabel, TxtPowerPercent, PbPower, _hp2, _alarm2);
                break;
            case 3:
                _hp3 = percent;
                PbPropulsion.Value = percent;
                TxtPropulsionPercent.Text = percent == 0 ? "ODCIĘTY" : $"{percent}%";
                UpdateCardVisuals(BorderPropulsion, TxtPropulsionIcon, TxtPropulsionLabel, TxtPropulsionPercent, PbPropulsion, _hp3, _alarm3);
                break;
        }
    }

    private void SetSubsystemIncidentBySlot(int subsystemIndex, bool isAlarm)
    {
        switch (subsystemIndex)
        {
            case 1:
                _alarm1 = isAlarm;
                UpdateCardVisuals(BorderO2, TxtO2Icon, TxtO2Label, TxtO2Percent, PbO2, _hp1, _alarm1);
                break;
            case 2:
                _alarm2 = isAlarm;
                UpdateCardVisuals(BorderPower, TxtPowerIcon, TxtPowerLabel, TxtPowerPercent, PbPower, _hp2, _alarm2);
                break;
            case 3:
                _alarm3 = isAlarm;
                UpdateCardVisuals(BorderPropulsion, TxtPropulsionIcon, TxtPropulsionLabel, TxtPropulsionPercent, PbPropulsion, _hp3, _alarm3);
                break;
        }
    }

    public void ClearAllAlarms()
    {
        _alarm1 = false;
        _alarm2 = false;
        _alarm3 = false;
        UpdateCardVisuals(BorderO2, TxtO2Icon, TxtO2Label, TxtO2Percent, PbO2, _hp1, false);
        UpdateCardVisuals(BorderPower, TxtPowerIcon, TxtPowerLabel, TxtPowerPercent, PbPower, _hp2, false);
        UpdateCardVisuals(BorderPropulsion, TxtPropulsionIcon, TxtPropulsionLabel, TxtPropulsionPercent, PbPropulsion, _hp3, false);
    }

    private void UpdateCardVisuals(Border border, TextBlock icon, TextBlock label, TextBlock percentText, ProgressBar pb, int hp, bool isAlarm)
    {
        if (hp == 0)
        {
            
            icon.Text = "💀 ";
            icon.Foreground = _destroyedBrush;
            label.Foreground = _destroyedBrush;
            percentText.Foreground = _destroyedBrush;
            border.BorderBrush = _destroyedBrush;
            pb.Foreground = _destroyedBrush;
        }
        else if (isAlarm)
        {
            
            icon.Text = "⚠ ";
            icon.Foreground = _redBrush;
            label.Foreground = _redBrush;
            percentText.Foreground = _redBrush;
            border.BorderBrush = _redBrush;
            pb.Foreground = _redBrush;
        }
        else
        {
            
            icon.Text = "✔ ";
            icon.Foreground = _greenBrush;
            border.BorderBrush = _greenBrush;

            if (hp <= 25)
            {
                label.Foreground = _redBrush;
                percentText.Foreground = _redBrush;
                pb.Foreground = _redBrush;
            }
            else if (hp <= 50)
            {
                label.Foreground = _yellowBrush;
                percentText.Foreground = _yellowBrush;
                pb.Foreground = _yellowBrush;
            }
            else
            {
                label.Foreground = _greenBrush;
                percentText.Foreground = _greenBrush;
                pb.Foreground = _greenBrush;
            }
        }
    }

    public void SetDrainFloors(int hullFloor, string stationId, int subFloor)
    {
        _hullFloor = Math.Clamp(hullFloor, 0, 100);
        _subFloor = Math.Clamp(subFloor, 0, 100);
        _drainStation = stationId ?? "";
        UpdateFloorMarks();
    }

    public void ClearDrainFloors()
    {
        _hullFloor = -1;
        _subFloor = -1;
        _drainStation = "";
        UpdateFloorMarks();
    }

    private void BarHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateFloorMarks();
    }

    private void UpdateFloorMarks()
    {
        PlaceFloorMark(HullFloorMark, HullBarHost, _hullFloor);
        int slot = string.IsNullOrEmpty(_drainStation) ? 0 : SlotForStation(_drainStation);
        PlaceFloorMark(O2FloorMark, O2BarHost, slot == 1 ? _subFloor : -1);
        PlaceFloorMark(PowerFloorMark, PowerBarHost, slot == 2 ? _subFloor : -1);
        PlaceFloorMark(PropulsionFloorMark, PropulsionBarHost, slot == 3 ? _subFloor : -1);
    }

    private static void PlaceFloorMark(Rectangle mark, FrameworkElement host, int percent)
    {
        if (percent < 0 || host.ActualWidth < 2)
        {
            mark.Visibility = Visibility.Collapsed;
            return;
        }

        mark.Visibility = Visibility.Visible;
        double w = host.ActualWidth;
        double x = (percent / 100.0) * w - 1.5;
        if (x < 0)
        {
            x = 0;
        }
        if (x > w - 3)
        {
            x = w - 3;
        }
        Canvas.SetLeft(mark, x);
        Canvas.SetTop(mark, 0);
        mark.Height = Math.Max(1, host.ActualHeight);
    }
}
