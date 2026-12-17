using System.Collections.Generic;

namespace HERALD.Models;

public class StationConfig
{
    public string StationId { get; set; } = string.Empty;

    public string Widget { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public string SystemIdLabel { get; set; } = string.Empty;

    public Dictionary<string, string> Texts { get; set; } = new();

    public string GetText(string key, string fallback)
    {
        if (Texts != null && Texts.TryGetValue(key, out string? value) && !string.IsNullOrEmpty(value))
        {
            return value;
        }
        return fallback;
    }
}
