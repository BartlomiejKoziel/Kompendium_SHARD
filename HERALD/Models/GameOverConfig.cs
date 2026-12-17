namespace HERALD.Models;

public class GameOverConfig
{
    public string Headline { get; set; } = "KATASTROFA STATKU";
    public string Subtitle { get; set; } = "GAME OVER";
    public string Footer { get; set; } = "MISJA ZAKOŃCZONA  •  PODSYSTEMY ODCIĘTE";
    public string HeaderStatus { get; set; } = "STATUS: KATASTROFA";
    public string ReasonHullZero { get; set; } = "Integralność kadłuba spadła do 0% — dekompresja statku.";
    public string ReasonAllSubsystemsZero { get; set; } = "Wszystkie podsystemy statku zostały zniszczone.";
    public string ReasonNoStations { get; set; } = "Brak aktywnych podsystemów do monitorowania.";
}
