using System;
using System.Collections.Generic;
using HERALD.Models;

namespace HERALD.Services;

public class IncidentEngine
{
    private ScenarioConfig? _config;
    private readonly Random _random = new();

    private int _nextIncidentIndex = 0;

    public Incident? CurrentIncident { get; private set; }
    public int SecondsToNextIncident { get; private set; }

    public int HullHp { get; private set; } = 100;
    public Dictionary<string, int> StationHealth { get; } = new();
    private readonly HashSet<string> _offlineStations = new();
    private readonly HashSet<string> _seenStations = new();
    public bool IsGameOver { get; private set; } = false;
    public bool IsMissionStarted { get; private set; } = false;
    public bool IsPaused { get; set; } = false;

    private int _drainDuration;
    private int _drainHullStart;
    private int _drainHullFloor;
    private int _drainSubStart;
    private int _drainSubFloor;
    private string _drainStation = "";

    public bool IsHpDraining { get; private set; }
    public int DrainHullFloor => _drainHullFloor;
    public int DrainSubFloor => _drainSubFloor;
    public string DrainStation => _drainStation;

    public event Action<Incident>? OnIncidentTriggered;
    public event Action<Incident>? OnIncidentPanic;
    public event Action<Incident, int, int>? OnIncidentResolved;
    public event Action<Incident, int, int>? OnIncidentFailed;
    public event Action<string>? OnStationDestroyed;
    public event Action<string>? OnGameOver;

    public void OnInit(ScenarioConfig config)
    {
        _config = config;
        IsGameOver = false;
        IsMissionStarted = false;
        IsPaused = false;
        HullHp = config.Vitals.InitialHullHp;

        _nextIncidentIndex = 0;
        StationHealth.Clear();
        _offlineStations.Clear();
        _seenStations.Clear();
        ClearHpDrain();
        foreach (StationConfig station in config.Stations)
        {
            if (!string.IsNullOrEmpty(station.StationId))
            {
                StationHealth[station.StationId] = 100;
            }
        }

        foreach (SubsystemBarConfig bar in config.Vitals.Subsystems)
        {
            if (!string.IsNullOrEmpty(bar.StationId))
            {
                StationHealth[bar.StationId] = bar.InitialHp;
            }
        }

    }

    public void Loop()
    {
        if (_config == null || IsGameOver || IsPaused) return;

        if (CurrentIncident == null)
        {
            if (!IsMissionStarted) return;

            if (SecondsToNextIncident > 0)
            {
                SecondsToNextIncident--;
            }

            if (SecondsToNextIncident <= 0)
            {
                TriggerNextIncident();
                if (CurrentIncident == null && !IsGameOver)
                {
                    ScheduleNextIncident();
                }
            }
            return;
        }

        if (!CurrentIncident.IsActive)
        {
            CurrentIncident = null;
            if (IsMissionStarted && !IsGameOver) ScheduleNextIncident();
            return;
        }

        if (CurrentIncident.RemainingSeconds > 0)
        {
            CurrentIncident.RemainingSeconds--;

            if (CurrentIncident.RemainingSeconds == _config.IncidentGenerator.PanicModeSeconds)
            {
                OnIncidentPanic?.Invoke(CurrentIncident);
            }
        }

        ApplyLinearHpDrain();

        if (CurrentIncident.RemainingSeconds <= 0)
        {
            FailCurrentIncident();
        }
    }

    private void BeginHpDrain(Incident incident)
    {
        _drainStation = incident.TargetStation;
        _drainDuration = Math.Max(1, incident.RepairTimeSeconds);
        _drainHullStart = HullHp;
        _drainHullFloor = Math.Max(0, HullHp - incident.PenaltyHullHp);
        _drainSubStart = StationHealth.ContainsKey(_drainStation) ? StationHealth[_drainStation] : 100;
        _drainSubFloor = Math.Max(0, _drainSubStart - incident.PenaltySubsystemHp);
        IsHpDraining = true;
    }

    private void ApplyLinearHpDrain()
    {
        if (!IsHpDraining || CurrentIncident == null)
        {
            return;
        }

        double t = 1.0 - (CurrentIncident.RemainingSeconds / (double)_drainDuration);
        if (t < 0) t = 0;
        if (t > 1) t = 1;

        HullHp = (int)Math.Round(_drainHullStart + (_drainHullFloor - _drainHullStart) * t);
        if (StationHealth.ContainsKey(_drainStation))
        {
            StationHealth[_drainStation] = (int)Math.Round(_drainSubStart + (_drainSubFloor - _drainSubStart) * t);
        }
    }

    private void ClearHpDrain()
    {
        IsHpDraining = false;
        _drainStation = "";
        _drainDuration = 0;
    }

    private void FailCurrentIncident()
    {
        if (CurrentIncident == null) return;

        var failedIncident = CurrentIncident;
        CurrentIncident.IsActive = false;
        CurrentIncident = null;

        HullHp = _drainHullFloor;
        string target = failedIncident.TargetStation;
        int hullLost = Math.Max(0, _drainHullStart - HullHp);
        int subLost = 0;
        if (StationHealth.ContainsKey(target))
        {
            subLost = Math.Max(0, _drainSubStart - _drainSubFloor);
            StationHealth[target] = _drainSubFloor;

            if (StationHealth[target] == 0)
            {
                OnStationDestroyed?.Invoke(target);
            }
        }

        ClearHpDrain();

        if (HullHp == 0)
        {
            IsGameOver = true;
            OnGameOver?.Invoke(GameOverTexts().ReasonHullZero);
        }
        else if (AllStationsDestroyed())
        {
            IsGameOver = true;
            OnGameOver?.Invoke(GameOverTexts().ReasonAllSubsystemsZero);
        }
        else
        {
            ScheduleNextIncident();
        }

        OnIncidentFailed?.Invoke(failedIncident, hullLost, subLost);
    }

    private bool AllStationsDestroyed()
    {
        if (_config == null || _config.Vitals.Subsystems.Count == 0)
        {
            return false;
        }

        bool sawBar = false;
        foreach (SubsystemBarConfig bar in _config.Vitals.Subsystems)
        {
            if (string.IsNullOrEmpty(bar.StationId))
            {
                continue;
            }

            sawBar = true;
            if (!StationHealth.ContainsKey(bar.StationId) || StationHealth[bar.StationId] > 0)
            {
                return false;
            }
        }

        return sawBar;
    }

    private GameOverConfig GameOverTexts()
    {
        return _config?.GameOver ?? new GameOverConfig();
    }

    public void StartMission()
    {
        if (_config == null || IsGameOver || IsMissionStarted) return;

        IsMissionStarted = true;
        ScheduleNextIncident();
    }

    public void SetStationOnline(string stationId, bool isOnline)
    {
        if (string.IsNullOrEmpty(stationId))
        {
            return;
        }
        if (isOnline)
        {
            _seenStations.Add(stationId);
            _offlineStations.Remove(stationId);
        }
        else
        {
            _seenStations.Add(stationId);
            _offlineStations.Add(stationId);
        }
    }

    public bool IsStationOffline(string stationId)
    {
        return _offlineStations.Contains(stationId);
    }

    public string GetStationLink(string stationId)
    {
        if (_offlineStations.Contains(stationId))
        {
            return "offline";
        }
        if (_seenStations.Contains(stationId))
        {
            return "online";
        }
        return "unknown";
    }

    private bool StationCanTakePuzzle(string stationId)
    {

        if (_offlineStations.Contains(stationId))
        {
            return false;
        }
        if (!StationHealth.ContainsKey(stationId))
        {
            return true;
        }
        return StationHealth[stationId] > 0;
    }

    public bool Resolve(string stationId)
    {
        if (CurrentIncident == null || !CurrentIncident.IsActive || IsGameOver) return false;

        if (CurrentIncident.TargetStation == stationId)
        {
            var resolvedIncident = CurrentIncident;
            CurrentIncident.IsActive = false;
            CurrentIncident.IsResolved = true;
            CurrentIncident = null;

            int hullLost = Math.Max(0, _drainHullStart - HullHp);
            int subLost = 0;
            if (StationHealth.ContainsKey(stationId))
            {
                subLost = Math.Max(0, _drainSubStart - StationHealth[stationId]);
            }

            ClearHpDrain();
            ScheduleNextIncident();
            OnIncidentResolved?.Invoke(resolvedIncident, hullLost, subLost);
            return true;
        }

        return false;
    }

    public void TriggerNextIncident()
    {
        if (!IsMissionStarted || IsGameOver) return;
        if (CurrentIncident != null && CurrentIncident.IsActive) return;
        if (_config == null || _config.Incidents.Count == 0) return;

        bool anyAlive = false;
        foreach (Incident inc in _config.Incidents)
        {
            if (!StationHealth.ContainsKey(inc.TargetStation) || StationHealth[inc.TargetStation] > 0)
            {
                anyAlive = true;
                break;
            }
        }

        if (!anyAlive)
        {
            IsGameOver = true;
            OnGameOver?.Invoke(GameOverTexts().ReasonNoStations);
            return;
        }

        int totalIncidents = _config.Incidents.Count;
        Incident? chosenIncident = null;
        int chosenIndex = -1;

        // Przeszukujemy awarie po kolei od _nextIncidentIndex z zapętleniem
        for (int offset = 0; offset < totalIncidents; offset++)
        {
            int candidateIndex = (_nextIncidentIndex + offset) % totalIncidents;
            Incident candidate = _config.Incidents[candidateIndex];

            if (StationCanTakePuzzle(candidate.TargetStation))
            {
                chosenIncident = candidate;
                chosenIndex = candidateIndex;
                break;
            }
        }

        if (chosenIncident == null)
        {
            // Wszystkie stacje mające jeszcze HP są tymczasowo offline - spróbuj ponownie za 5 sekund
            SecondsToNextIncident = 5;
            return;
        }

        // Następna awaria rozpocznie się od kolejnej pozycji w scenariuszu
        _nextIncidentIndex = (chosenIndex + 1) % totalIncidents;

        chosenIncident.IsActive = true;
        chosenIncident.IsAcknowledged = false;
        chosenIncident.IsResolved = false;
        chosenIncident.RemainingSeconds = chosenIncident.RepairTimeSeconds;

        CurrentIncident = chosenIncident;
        BeginHpDrain(chosenIncident);
        OnIncidentTriggered?.Invoke(chosenIncident);
    }

    public void TriggerRandomIncident() => TriggerNextIncident();

    public void AcknowledgeIncident()
    {
        if (CurrentIncident != null)
        {
            CurrentIncident.IsAcknowledged = true;
        }
    }

    private void ScheduleNextIncident()
    {
        if (_config == null || IsGameOver) return;

        int minSec;
        int maxSec;
        if (_config.IncidentGenerator.MinIntervalSeconds > 0)
        {
            minSec = _config.IncidentGenerator.MinIntervalSeconds;
            maxSec = _config.IncidentGenerator.MaxIntervalSeconds;
        }
        else
        {
            minSec = _config.IncidentGenerator.MinIntervalMinutes * 60;
            maxSec = _config.IncidentGenerator.MaxIntervalMinutes * 60;
        }

        SecondsToNextIncident = _random.Next(minSec, maxSec + 1);
    }
}
