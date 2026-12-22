using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace POE2Radar.Core.Game;

internal sealed class CampaignProgress
{
    [JsonPropertyName("character")] public required string Character { get; init; }
    [JsonPropertyName("league")] public required string League { get; init; }
    [JsonPropertyName("area")] public required string Area { get; init; }
    [JsonPropertyName("instance")] public uint Instance { get; init; }
    [JsonPropertyName("origin")] public string? Origin { get; init; }
    [JsonPropertyName("legs")] public string[]? Legs { get; init; }
    [JsonPropertyName("pending")] public string? Pending { get; init; }
    [JsonPropertyName("passed")] public required string[] Passed { get; init; }
    [JsonPropertyName("reached")] public string[]? Reached { get; init; }
    [JsonPropertyName("visited")] public string[]? Visited { get; init; }
    [JsonPropertyName("items")] public string[]? Items { get; init; }
    [JsonPropertyName("waypoints")] public string[]? Waypoints { get; init; }
    [JsonPropertyName("interrupted")] public InterruptedRoute? Interrupted { get; init; }
    [JsonPropertyName("coreSurvey")] public CoreSurvey? CoreSurvey { get; init; }
    [JsonPropertyName("checkpoints")] public CheckpointProgress? Checkpoints { get; init; }
    [JsonPropertyName("freythorn")] public FreythornProgress? Freythorn { get; init; }
}

internal sealed record FreythornProgress(long GameSession, uint Instance, uint[] Completed);

internal sealed class CampaignProgressFile(string directory, string character, string league)
{
    private readonly string _path = Path.Combine(directory, "poe2-1.0-" +
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(league + "\0" + character))) + ".json");
    private string? _lastSnapshot;

    public CampaignProgress? Load()
    {
        string json;
        try { json = File.ReadAllText(_path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        var state = JsonSerializer.Deserialize<CampaignProgress>(json)
            ?? throw new JsonException("Campaign progress is null.");
        if (state.Area is null || state.Passed is null)
            throw new JsonException("Campaign progress fields are null.");
        _lastSnapshot = JsonSerializer.Serialize(state);
        return state;
    }

    public void Save(CampaignProgress state)
    {
        var json = JsonSerializer.Serialize(state);
        if (json == _lastSnapshot) return;
        Directory.CreateDirectory(directory);
        var temporary = _path + ".tmp";
        try
        {
            File.WriteAllText(temporary, json);
            File.Move(temporary, _path, overwrite: true);
        }
        finally { File.Delete(temporary); }
        _lastSnapshot = json;
    }
}
