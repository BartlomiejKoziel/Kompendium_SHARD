namespace HERALD.Models;

public class Incident
{
    public string Id { get; set; } = string.Empty;
    public string TargetStation { get; set; } = string.Empty;
    public string AlarmTitle { get; set; } = string.Empty;
    public string TerminalAlert { get; set; } = string.Empty;
    public int RepairTimeSeconds { get; set; } = 600;

    public int PenaltyHullHp { get; set; } = 10;
    public int PenaltySubsystemHp { get; set; } = 25;

    public bool IsActive { get; set; }
    public bool IsAcknowledged { get; set; }
    public bool IsResolved { get; set; }
    public int RemainingSeconds { get; set; } 
}
