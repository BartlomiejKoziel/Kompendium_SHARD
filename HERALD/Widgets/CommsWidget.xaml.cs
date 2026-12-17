using System;
using System.Windows.Controls;
using System.Windows.Media;
using HERALD.Models;

namespace HERALD.Widgets
{
    public partial class CommsWidget : UserControl, IWidget
    {
        public string StationId { get; set; } = "MODULE_04_AI";
        private int _lastStreak = 0;
        private bool _isDestroyed = false;

        private readonly SolidColorBrush _brushCyan = new(Color.FromRgb(0, 218, 243));
        private readonly SolidColorBrush _brushGreen = new(Color.FromRgb(89, 250, 126));
        private readonly SolidColorBrush _brushRed = new(Color.FromRgb(255, 180, 171));
        private readonly SolidColorBrush _brushDark = new(Color.FromRgb(51, 53, 56));
        private readonly SolidColorBrush _brushOutline = new(Color.FromRgb(81, 69, 50));
        private readonly SolidColorBrush _brushTextMuted = new(Color.FromRgb(214, 196, 172));

        private string _coreIdle = "RDZEŃ SI: CZUWANIE  •  SERIA 0/6";
        private string _coreCalibrating = "RDZEŃ SI: KALIBRACJA  •  SERIA {n}/6";
        private string _coreWrong = "RDZEŃ SI: ANOMALIA  •  SERIA 0/6";
        private string _coreSolved = "RDZEŃ SI: STABILNY  •  SERIA 6/6";
        private string _coreIncident = "RDZEŃ SI: AWARIA  •  {s}s NA NAPRAWĘ";
        private string _coreDestroyed = "RDZEŃ SI: ODCIĘTY  •  BRAK ZASILANIA";

        private string _streakHeader = "SYNCHRONIZACJA RDZENIA:";
        private string _node1Label = "WĘZEŁ 01";
        private string _node2Label = "WĘZEŁ 02";
        private string _node3Label = "WĘZEŁ 03";

        public CommsWidget()
        {
            InitializeComponent();
        }

        public void ApplyStationTexts(StationConfig station)
        {
            if (!string.IsNullOrEmpty(station.Title))
            {
                TxtTitle.Text = station.Title;
            }
            if (!string.IsNullOrEmpty(station.SystemIdLabel))
            {
                TxtSystemId.Text = station.SystemIdLabel;
            }

            // Nagłówek paska serii / synchronizacji
            _streakHeader = station.GetText("streak_header", station.GetText("sync_header", _streakHeader));
            TxtStreakHeader.Text = _streakHeader;

            // Wspólny prefiks/szablon dla węzłów (np. "KANAŁ" lub "KANAŁ {n}")
            string nodeLabel = station.GetText("node_label", station.GetText("node_prefix", ""));
            if (!string.IsNullOrWhiteSpace(nodeLabel))
            {
                if (nodeLabel.Contains("{n}"))
                {
                    _node1Label = nodeLabel.Replace("{n}", "1");
                    _node2Label = nodeLabel.Replace("{n}", "2");
                    _node3Label = nodeLabel.Replace("{n}", "3");
                }
                else if (nodeLabel.Contains("{nn}"))
                {
                    _node1Label = nodeLabel.Replace("{nn}", "01");
                    _node2Label = nodeLabel.Replace("{nn}", "02");
                    _node3Label = nodeLabel.Replace("{nn}", "03");
                }
                else
                {
                    _node1Label = $"{nodeLabel.Trim()} 01";
                    _node2Label = $"{nodeLabel.Trim()} 02";
                    _node3Label = $"{nodeLabel.Trim()} 03";
                }
            }

            // Dedykowane etykiety dla każdego z 3 węzłów/wyświetlaczy (nadpisują prefiks)
            _node1Label = station.GetText("node_1", station.GetText("channel_1", station.GetText("node_1_label", _node1Label)));
            _node2Label = station.GetText("node_2", station.GetText("channel_2", station.GetText("node_2_label", _node2Label)));
            _node3Label = station.GetText("node_3", station.GetText("channel_3", station.GetText("node_3_label", _node3Label)));

            TxtNode1Label.Text = _node1Label;
            TxtNode2Label.Text = _node2Label;
            TxtNode3Label.Text = _node3Label;

            _coreIdle = station.GetText("core_idle", _coreIdle);
            _coreCalibrating = station.GetText("core_calibrating", _coreCalibrating);
            _coreWrong = station.GetText("core_wrong", _coreWrong);
            _coreSolved = station.GetText("core_solved", _coreSolved);
            _coreIncident = station.GetText("core_incident", _coreIncident);
            _coreDestroyed = station.GetText("core_destroyed", _coreDestroyed);

            if (!_isDestroyed)
            {
                TxtCoreStatus.Text = _coreIdle;
            }
        }

        public void UpdateTelemetry(string payload)
        {
            if (_isDestroyed) return;

            if (payload.StartsWith("PUZ:"))
            {
                string[] parts = payload.Substring(4).Split(':');
                if (parts.Length >= 2)
                {
                    string ruleType = FormatRuleName(parts[0]);
                    string[] nums = parts[1].Split(',');
                    if (nums.Length >= 3)
                    {
                        TxtNode1Value.Text = nums[0];
                        TxtNode2Value.Text = nums[1];
                        TxtNode3Value.Text = nums[2];
                    }
                    TxtCoreStatus.Text = _coreCalibrating.Replace("{n}", _lastStreak.ToString());
                    SetNodesState("ANALIZA", _brushCyan);
                }
            }
            else if (payload.StartsWith("STREAK:"))
            {
                if (int.TryParse(payload.Substring(7).Trim(), out int streak))
                {
                    _lastStreak = streak;
                    UpdateStreakVisuals(streak);
                    TxtCoreStatus.Text = _coreCalibrating.Replace("{n}", streak.ToString());
                    SetNodesState("ANALIZA", _brushCyan);
                }
            }
            else if (payload == "WRONG")
            {
                _lastStreak = 0;
                FlashErrorVisuals();
                TxtCoreStatus.Text = _coreWrong;
            }
            else if (payload.StartsWith("BTN:"))
            {
                if (int.TryParse(payload.Substring(4).Trim(), out int btnIdx))
                {
                    HighlightNode(btnIdx);
                }
            }
            else if (payload == "SOLVED")
            {
                _lastStreak = 6;
                UpdateStreakVisuals(6);
                TxtCoreStatus.Text = _coreSolved;
                SetNodesState("ZATWIERDZONY", _brushGreen);
            }
        }

        private void UpdateStreakVisuals(int streak)
        {
            int percent = (int)Math.Round((streak / 6.0) * 100);
            TxtStreakPercent.Text = $"{percent}% (SERIA {streak}/6)";
            TxtStreakPercent.Foreground = streak == 6 ? _brushGreen : _brushCyan;

            Border[] segs = { Seg1, Seg2, Seg3, Seg4, Seg5, Seg6 };
            for (int i = 0; i < segs.Length; i++)
            {
                if (i < streak)
                {
                    segs[i].Background = _brushCyan;
                    segs[i].BorderBrush = _brushGreen;
                }
                else
                {
                    segs[i].Background = _brushDark;
                    segs[i].BorderBrush = _brushOutline;
                }
            }
        }

        private void FlashErrorVisuals()
        {
            TxtStreakPercent.Text = "ANOMALIA (RESET)";
            TxtStreakPercent.Foreground = _brushRed;

            Border[] segs = { Seg1, Seg2, Seg3, Seg4, Seg5, Seg6 };
            foreach (var seg in segs)
            {
                seg.Background = _brushRed;
                seg.BorderBrush = _brushRed;
            }

            SetNodesState("BŁĄD", _brushRed);
        }

        private void HighlightNode(int nodeIdx)
        {
            TextBlock[] stateLabels = { TxtNode1State, TxtNode2State, TxtNode3State };
            if (nodeIdx >= 1 && nodeIdx <= 3)
            {
                stateLabels[nodeIdx - 1].Text = "IMPULS";
                stateLabels[nodeIdx - 1].Foreground = _brushGreen;
            }
        }

        private void SetNodesState(string stateText, Brush color)
        {
            TxtNode1State.Text = stateText;
            TxtNode2State.Text = stateText;
            TxtNode3State.Text = stateText;

            TxtNode1State.Foreground = color;
            TxtNode2State.Foreground = color;
            TxtNode3State.Foreground = color;
        }

        public void SetIncidentState(bool isBroken, string alertTitle, string alertMessage, int remainingSeconds)
        {
            if (_isDestroyed) return;

            if (isBroken)
            {
                WidgetBorder.BorderBrush = _brushRed;
                TxtCoreStatus.Text = _coreIncident.Replace("{s}", remainingSeconds.ToString());
                TxtCoreStatus.Foreground = _brushRed;
            }
            else
            {
                WidgetBorder.BorderBrush = _brushCyan;
                TxtCoreStatus.Foreground = _brushCyan;
                ResetWidget();
            }
        }

        public void SetActiveTargetState(bool isActive, string taskDescription)
        {
            if (_isDestroyed) return;

            if (isActive)
            {
                TxtCoreStatus.Text = "RDZEŃ SI: CEL  •  " + taskDescription;
            }
            else
            {
                ResetWidget();
            }
        }

        public void ResetWidget()
        {
            if (_isDestroyed) return;

            _lastStreak = 0;
            WidgetBorder.BorderBrush = _brushCyan;
            TxtCoreStatus.Foreground = _brushCyan;
            TxtCoreStatus.Text = _coreIdle;
            UpdateStreakVisuals(0);
            SetNodesState("STANDBY", _brushTextMuted);
        }

        public void SetDestroyed()
        {
            _isDestroyed = true;
            _lastStreak = 0;
            WidgetBorder.BorderBrush = _brushDark;
            TxtCoreStatus.Foreground = _brushRed;
            TxtCoreStatus.Text = _coreDestroyed;
            UpdateStreakVisuals(0);
            SetNodesState("ODCIĘTY", _brushRed);
        }

        private static string FormatRuleName(string rule)
        {
            if (rule.Equals("PARZYSTOSC", StringComparison.OrdinalIgnoreCase) || rule.Contains("PARZYST")) return "WSKAŻ LICZBĘ PARZYSTĄ";
            if (rule.Equals("PODZIELNE_5", StringComparison.OrdinalIgnoreCase) || rule.Contains("PODZIEL")) return "WSKAŻ PODZIELNĄ PRZEZ 5";
            if (rule.Equals("TYSIACE", StringComparison.OrdinalIgnoreCase) || rule.Contains("TYSI")) return "WSKAŻ INNY RZĄD TYSIĘCY";
            if (rule.Equals("NAJWIEKSZA", StringComparison.OrdinalIgnoreCase) || rule.Contains("NAJWI")) return "WSKAŻ NAJWIĘKSZĄ LICZBĘ";
            return rule;
        }
    }
}
