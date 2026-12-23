using System.Reflection;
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

    // The local session log is never part of the manual summary upload.
    private readonly string _file = Path.Combine(config, "logs",
        $"quest-{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}-{Environment.ProcessId}.jsonl");
    private static readonly string Build = typeof(QuestSession).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? Version;
    private int? _pid;
    private IReadOnlyList<POE2Radar.Core.Game.CampaignSearchArea>? _searches;
    private (string State, string View, string? Target, int Points, bool Drawn, string? Reason, string? Portal, bool Corner)? _previous;

    public void Start(int selectedPid = 0)
    {
        _pid = selectedPid > 0 ? selectedPid : null;
        Record("start");
    }

    public void Attached(int pid)
    {
        _pid = pid;
        Append("attached");
    }

    public void Route(string state, string view, Objective? target = null, int points = 0,
        int segments = 0, double? endGap = null, string? reason = null, string? portal = null,
        IReadOnlyList<POE2Radar.Core.Game.CampaignSearchArea>? searches = null, int cornerSegments = 0)
    {
        var next = (state, view, target?.Id, points, segments > 0, reason, portal, cornerSegments > 0);
        if (_previous == next && ReferenceEquals(_searches, searches)) return;
        _searches = searches;
        _previous = next;
        Append("route", route: new
        {
            state, reason, view, points, segments, cornerSegments, portal,
            searchAreas = searches?.Select(s => new { x = s.Center.X, y = s.Center.Y, radius = s.Radius }),
            targetX = target?.Grid.X, targetY = target?.Grid.Y, endGap
        });
    }

    private (bool Open, string Active)? _lastPassives;

    public void Passives(bool open, IReadOnlyDictionary<ushort, bool> rewards)
    {
        var active = rewards.Where(x => x.Value).Select(x => x.Key).Order().ToArray();
        var key = (open, string.Join(",", active));
        if (_lastPassives == key) return;
        _lastPassives = key;
        Append("campaign-passives", passives: new
        {
            open, active, inactive = rewards.Where(x => !x.Value).Select(x => x.Key).Order().ToArray()
        });
    }

    private void Append(string kind, string? error = null, object? route = null, object? passives = null)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            var entry = new
            {
                utc = DateTimeOffset.UtcNow, build = Build, pid = _pid,
                @event = kind, area = _area, goal = _goal, error, route, passives
            };
            File.AppendAllText(_file, JsonSerializer.Serialize(entry) + Environment.NewLine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Quest session log write failed: {ex.Message}");
        }
    }

    public void Stop() => Record("stop");

    public void Enter(string area)
    {
        _lastPassives = null;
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
        if (kind is "goal" or "enter") _previous = null;
        Append(kind, error);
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
