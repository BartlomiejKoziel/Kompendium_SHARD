using System.Collections.Generic;

namespace HERALD.Models;

public class VitalsConfig
{
    public string HullLabel { get; set; } = "PASEK ŻYCIA STATKU";
    public int InitialHullHp { get; set; } = 100;

    public List<SubsystemBarConfig> Subsystems { get; set; } = new();

    public SubsystemBarConfig? FindBar(string stationId)
    {
        foreach (SubsystemBarConfig bar in Subsystems)
        {
            if (bar.StationId == stationId)
            {
                return bar;
            }
        }
        return null;
    }
}
