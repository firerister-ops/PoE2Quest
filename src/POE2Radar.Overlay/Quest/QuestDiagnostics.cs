using System.Text.Json;

namespace POE2Radar.Overlay;

// The report contains only campaign codes, rule keys and error categories.
// Never serialize the view, game objects, progress file or exception message.
internal sealed class QuestDiagnostics(string config)
{
    private sealed record Entry(DateTimeOffset Utc, string Event, string? Area, string? Goal, string? Error);
    private static readonly string Version = typeof(QuestSession).Assembly.GetName().Version!.ToString();
    private readonly List<Entry> _events = [];
    private string? _area, _goal;
    private int _visits, _changes, _errors;

    public void Start() => Record("start");
    public void Stop() => Record("stop");

    public void Enter(string area)
    {
        _area = area;
        _goal = null;
        _visits++;
        Record("enter");
    }

    public void Goal(string? key)
    {
        if (_goal == key) return;
        _goal = key;
        _changes++;
        Record("goal");
    }

    public void Error(string operation, Exception ex)
    {
        var error = $"{operation}/{ex.GetType().Name}/0x{ex.HResult:X8}";
        if (_events.Count > 0 && _events[^1].Error == error) return;
        _errors++;
        Record("error", error);
    }

    private void Record(string kind, string? error = null)
    {
        _events.Add(new(DateTimeOffset.UtcNow, kind, _area, _goal, error));
        var path = Path.Combine(config, "quest-summary.json");
        try
        {
            Directory.CreateDirectory(config);
            var summary = new
            {
                product = "PoE2Quest", clientVersion = Version, updatedUtc = _events[^1].Utc,
                visits = _visits, goalChanges = _changes, errors = _errors, events = _events
            };
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(summary, JsonSerializerOptions.Web));
            File.Move(path + ".tmp", path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Quest summary write failed: {ex.Message}");
        }
    }
}
