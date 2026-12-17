using System;
using System.IO;
using System.Text.Json;
using HERALD.Models;

namespace HERALD.Services;

public static class ScenarioDeserializer
{
    
    public static ScenarioConfig? Load(string filePath, out string? errorText)
    {
        errorText = null;

        if (!File.Exists(filePath))
        {
            errorText = $"Brak pliku scenariusza: {filePath}";
            return null;
        }

        try
        {
            string json = File.ReadAllText(filePath);
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            };
            return JsonSerializer.Deserialize<ScenarioConfig>(json, options);
        }
        catch (Exception ex)
        {
            errorText = $"Nie wczytano scenariusza ({Path.GetFileName(filePath)}): {ex.Message}";
            return null;
        }
    }
}
