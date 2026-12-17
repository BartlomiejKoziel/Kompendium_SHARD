using HERALD.Models;

namespace HERALD.Widgets;

public interface IWidget
{
    
    string StationId { get; set; }

    void ApplyStationTexts(StationConfig station);

    void UpdateTelemetry(string payload);

    void SetIncidentState(bool isBroken, string alertTitle, string alertMessage, int remainingSeconds);

    void SetActiveTargetState(bool isActive, string taskDescription);

    void ResetWidget();

    void SetDestroyed();
}
