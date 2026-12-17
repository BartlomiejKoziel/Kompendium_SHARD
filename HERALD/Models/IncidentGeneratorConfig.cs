namespace HERALD.Models;

public class IncidentGeneratorConfig
{
    
    public int MinIntervalMinutes { get; set; } = 15;
    public int MaxIntervalMinutes { get; set; } = 25;

    public int MinIntervalSeconds { get; set; } = 0;
    public int MaxIntervalSeconds { get; set; } = 0;

    public int DefaultRepairTimeSeconds { get; set; } = 600;
    public int DefaultPenaltyHullHp { get; set; } = 10;
    public int DefaultPenaltySubsystemHp { get; set; } = 25;
    public int PanicModeSeconds { get; set; } = 60;
}
