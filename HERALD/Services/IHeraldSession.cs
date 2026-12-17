using HERALD.Models;

namespace HERALD.Services;

// metody wymagane przez truthwatcher i telegram
public interface IHeraldSession
{
    string GetModuleState(string id);
    void SetModuleState(string moduleId, string state);
    void ApplyLoadedScenario(ScenarioConfig scenario, string scenarioFileName);
    void AppendBridgeChat(string from, string text);
}
