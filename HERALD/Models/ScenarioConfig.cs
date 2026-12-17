using System.Collections.Generic;

namespace HERALD.Models;

public class ScenarioConfig
{
    public string ScenarioId { get; set; } = "";
    public string GameMode { get; set; } = "INCIDENT_SIMULATOR";
    public string HeaderTitle { get; set; } = "ARES-OS // BRIDGE COMMAND"; 
    public string StartupMessage { get; set; } = "";
    public string MissionStartMessage { get; set; } = "";
    public string ConsoleTitle { get; set; } = "TERMINAL // LOGI OPERACYJNE";
    public string SenderName { get; set; } = "MISTRZ GRY";

    public VitalsConfig Vitals { get; set; } = new();
    public GameOverConfig GameOver { get; set; } = new();
    public List<StationConfig> Stations { get; set; } = new();
    public IncidentGeneratorConfig IncidentGenerator { get; set; } = new();
    public List<Incident> Incidents { get; set; } = new(); 
}
