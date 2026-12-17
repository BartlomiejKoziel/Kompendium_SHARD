using System.Windows;
using System.Windows.Controls;
using HERALD.Models;

namespace HERALD.Widgets
{
    public partial class RadarScanWidget : UserControl, IWidget
    {
        public string StationId { get; set; } = "MODULE_02_POTEN";
        
        private bool _trackPosition;
        private bool _isDestroyed;

        private string _coordIdle = "COORD: [ X: -- // Y: -- // Z: -- ]";
        private string _coordLive = "COORD: [ X: {x} // Y: {y} // Z: {z} ]";
        private string _coordSolved = "COORD: [ SYNCHRONIZACJA 3D // ZABLOKOWANO ]";
        private string _coordDestroyed = "COORD: [ ODCIĘTY // BRAK TELEMETRII ]";
        private string _coordIncident = "AWARIA: DRYF WEKTORA ({s}s)";

        public RadarScanWidget()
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

            _coordIdle = station.GetText("coord_idle", _coordIdle);
            _coordLive = station.GetText("coord_live", _coordLive);
            _coordSolved = station.GetText("coord_solved", _coordSolved);
            _coordDestroyed = station.GetText("coord_destroyed", _coordDestroyed);
            _coordIncident = station.GetText("coord_incident", _coordIncident);

            if (!_isDestroyed && !_trackPosition)
            {
                TxtCoords.Text = _coordIdle;
            }
        }

        public void UpdateTelemetry(string payload)
        {
            if (_isDestroyed)
            {
                return;
            }
            if (payload.StartsWith("POS:"))
            {
                if (!_trackPosition)
                {
                    return;
                }
                string[] parts = payload.Substring(4).Split(separator);
                if (parts.Length >= 3)
                {
                    int x, y, z;
                    int displayX = 50;
                    int displayY = 50;
                    int displayZ = 50;

                    if (int.TryParse(parts[0], out x))
                    {
                        displayX = 100 - x;
                    }
                    if (int.TryParse(parts[1], out y))
                    {
                        displayY = y;
                    }
                    if (int.TryParse(parts[2], out z))
                    {
                        displayZ = 100 - z;
                        SetZLevel(displayZ);
                    }

                    MoveBlip(displayX, displayY);

                    TxtCoords.Text = _coordLive
                        .Replace("{x}", displayX.ToString())
                        .Replace("{y}", displayY.ToString())
                        .Replace("{z}", displayZ.ToString());
                }
            }
            else if (payload == "SOLVED")
            {
                TxtCoords.Text = _coordSolved;
            }
        }

        private void MoveBlip(int x, int y)
        {
            if (x < 0) x = 0;
            if (x > 100) x = 100;
            if (y < 0) y = 0;
            if (y > 100) y = 100;

            double left = (x / 100.0) * 152.0;
            double top = (y / 100.0) * 152.0;
            PlayerBlip.Margin = new Thickness(left, top, 0, 0);
        }

        private void SetZLevel(int z)
        {
            if (z < 0) z = 0;
            if (z > 100) z = 100;
            PbZLevel.Value = z;
        }
        private static readonly char[] separator = new[] { ',', ':' };

        public void SetIncidentState(bool isBroken, string alertTitle, string alertMessage, int remainingSeconds)
        {
            if (_isDestroyed)
            {
                return;
            }
            if (isBroken)
            {
                _trackPosition = true;
                TxtCoords.Text = _coordIncident.Replace("{s}", remainingSeconds.ToString());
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
                _trackPosition = true;
                TxtCoords.Text = $"CEL: {taskDescription}";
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
            _trackPosition = false;
            TxtCoords.Text = _coordIdle;
            PlayerBlip.Margin = new Thickness(76, 76, 0, 0);
            PlayerBlip.Opacity = 1.0;
            SetZLevel(50);
        }

        public void SetDestroyed()
        {
            _isDestroyed = true;
            _trackPosition = false;
            TxtCoords.Text = _coordDestroyed;
            PlayerBlip.Opacity = 0.15;
            SetZLevel(0);
        }
    }
}
