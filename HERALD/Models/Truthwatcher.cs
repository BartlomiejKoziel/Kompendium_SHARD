using System.Collections.Generic;

namespace HERALD.Models;

public class GameState
{
    public string Phase { get; set; } = "WaitingForArm"; 
    public string ScenarioFile { get; set; } = "";       
    public string HeaderTitle { get; set; } = "";        
    public bool UsbConnected { get; set; } = false;      
    public string UsbPort { get; set; } = "";            
    public List<string> SerialPorts { get; set; } = new(); 
    public bool SerialDetecting { get; set; }            
    public bool MissionStarted { get; set; } = false;    
    public bool GameOver { get; set; } = false;          
    public int HullHp { get; set; } = 100;               
    public int? HullFloorHp { get; set; }                
    public string HullLabel { get; set; } = "KADŁUB";    
    public List<SubsystemHpInfo> Subsystems { get; set; } = new(); 
    public int SecondsToNextIncident { get; set; } = 0;  
    public ActiveIncidentInfo? CurrentIncident { get; set; } 
    public bool IsPreflightRunning { get; set; } = false;    
    public List<PreflightReport> Preflight { get; set; } = new(); 
    public List<ModuleStatus> ModulesStates { get; set; } = new(); 
    public List<GameLogEntry> GameLogs { get; set; } = new();      
    public List<ChatMessage> ChatHistory { get; set; } = new();    
}

public class ActiveIncidentInfo
{
    public string AlarmTitle { get; set; } = "";       
    public string TargetStation { get; set; } = "";    
    public int RemainingSeconds { get; set; } = 0;     
}

public class ModuleStatus
{
    public string Id { get; set; } = "";               
    public string State { get; set; } = "UNKNOWN";     
    public string Link { get; set; } = "unknown";      
    public bool Online { get; set; } = false;          
    public string Telemetry { get; set; } = "";        
}

public class SubsystemHpInfo
{
    public string StationId { get; set; } = "";        
    public string Label { get; set; } = "";            
    public int Hp { get; set; } = 100;                 
    public int? FloorHp { get; set; }                  
    public bool InAlarm { get; set; }                  
}

public class GameLogEntry
{
    public string Time { get; set; } = "";             
    public string Source { get; set; } = "";           
    public string Text { get; set; } = "";             
}

public class ChatMessage
{
    public string Time { get; set; } = "";             
    public string From { get; set; } = "";             
    public string Text { get; set; } = "";             
}

public class PreflightReport
{
    public string ModuleId { get; set; } = "";         
    public double PdrPercent { get; set; } = 0.0;      
    public double AvgRttMs { get; set; } = 0.0;        
    public double MaxRttMs { get; set; } = 0.0;        
    public Dictionary<string, int> Attempts { get; set; } = new(); 
    public int EventsTotal { get; set; } = 0;          
    public int EventsOk { get; set; } = 0;             
    public string Grade { get; set; } = "none";        
    public string Recommendation { get; set; } = "";   
}

public class ArmRequest
{
    public string FileName { get; set; } = "";         
}

public class ChatRequest
{
    public string Sender { get; set; } = "MISTRZ GRY"; 
    public string Text { get; set; } = "";             
}

public class SerialConnectRequest
{
    public string PortName { get; set; } = "";         
}

public class ApiResponse
{
    public bool IsOK { get; set; }                     
    public string? Error { get; set; }                 

    public static ApiResponse Success() => new() { IsOK = true, Error = null };
    public static ApiResponse Fail(string error) => new() { IsOK = false, Error = error };
}
