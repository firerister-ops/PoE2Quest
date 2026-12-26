using Vec = System.Numerics.Vector2;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;
using Mark = POE2Radar.Core.Game.Poe2Live.Landmark;
using POE2Radar.Core.Pathfinding;

namespace POE2Radar.Core.Game;

// Only zone and objective identities survive regeneration. Never save a world
// position, an actor ID or the layout of the waypoint menu as character state.
internal sealed record InterruptedRoute(string Area, string? Pending, string? Stage, bool Backtracking);

public sealed partial class CampaignGuide
{
    private readonly HashSet<string> _waypoints = new(StringComparer.Ordinal);
    private InterruptedRoute? _interrupted;
    private Anchor? _localWaypoint;
    private string[] _returnPath = [];
    private const string TownJourneyPrefix = "journey/town/";
    private readonly Dictionary<char, float> _townWaypointSeconds = [];

    private string? PendingTownJourney() => _legs.FirstOrDefault(k => k.StartsWith(TownJourneyPrefix, StringComparison.Ordinal))
        ?[TownJourneyPrefix.Length..];

    private string? TownJourneyDestination() => _area.EndsWith("_town", StringComparison.Ordinal)
        ? PendingTownJourney() ?? (_legs.Contains(ArenaTownTransfer) ? ArenaOnwardWaypoint() : null)
        : null;

    public void ObserveJourneyChoice(string? viaTown)
    {
        if (!Field(_area) || PendingTownJourney() == viaTown) return;
        _legs.RemoveWhere(k => k.StartsWith(TownJourneyPrefix, StringComparison.Ordinal));
        if (viaTown != null) _legs.Add(TownJourneyPrefix + viaTown);
        SaveProgress();
    }

    private Goal? TownJourneyWaypoint(string destination, string? name = null)
    {
        var wp = _localWaypoint ?? _anchors.Values.Where(a => IsTownWaypoint(a.Name))
            .Select(a => (Anchor?)a).FirstOrDefault();
        return wp is { } pad
            ? new(new(_area, destination, TravelStage, [], "journeyWaypoint", "entity", pad.Name,
                "Путевая точка → " + (name ?? ArenaOnwardName(destination))), "e:" + pad.Id, pad.Grid, pad.Id)
            : null;
    }

    public JourneyOptions? Journey(bool portalAvailable, float loadSeconds)
    {
        if (!IsCampaign || !Field(_area) || InTrial || _current is not { } current ||
            current.Rule.HandIn != null || ActiveStage?.Home != null) return null;
        var key = current.Rule.Key;
        string? destination = key switch
        {
            "arenaOnwardWaypoint" => ArenaOnwardWaypoint(),
            "returnWaypoint" => current.Rule.Destination,
            _ => null
        };
        if (destination == null)
        {
            // Only already-selected onward exits qualify. Never skip a boss,
            // pickup or NPC just because a waypoint exists beyond it.
            var stage = ActiveStage;
            var exitKey = stage?.Key switch
            {
                null => key,
                "enterGrotto" or "enterTombs" or "estatesApproach" or "enterEstate" or "toProcession"
                    or "afterNero" or "enterTerraces" or "enterSquare" or "enterDomain" or "enterNexus" => stage.Tile,
                _ => null
            };
            if (exitKey == null || (!DestinationTile(exitKey) && exitKey is not ("cradle" or "square" or "templar"))) return null;
            if (ActiveStage is { Tile: not null } && current.Rule.Selector == "entity" &&
                !current.Rule.Match.Contains("Transition", StringComparison.Ordinal)) return null;
            destination = _rules.FirstOrDefault(r => r.Key == exitKey && r.Destination != _area)?.Destination;
        }
        if (destination == null || destination == _area || !_waypoints.Contains(destination) ||
            ReturnWaypoint(destination) == null) return null;
        var waypoint = _localWaypoint?.Grid;
        if (waypoint == null && Checkpoints.FirstOrDefault(p => p.IsWaypoint) is { Id: > 0 } saved)
            waypoint = new(saved.X, saved.Y);
        return new(destination, ArenaOnwardName(destination),
            key is "returnWaypoint" or "arenaOnwardWaypoint" || waypoint is not { } p ? null : ((int)p.X, (int)p.Y),
            portalAvailable, loadSeconds, _townWaypointSeconds.GetValueOrDefault(_area[1], 5));
    }

    public void ObserveAvailableWaypoint(string area)
    {
        if (IsCampaign && CampaignArea(area) && area != "G_Endgame_Town" && !area.EndsWith("_town", StringComparison.Ordinal))
            _waypoints.Add(area);
    }

    private static bool Field(string area) => CampaignArea(area) && !area.EndsWith("_town", StringComparison.OrdinalIgnoreCase);

    // Walk only forward campaign links that this character has actually traversed.
    // The cemetery tombs and the three dreams return to their hub by design.
    private string[] ForwardPath(string start, string end)
    {
        if (!Field(start) || !Field(end) || start == end || start[1] != end[1]) return [];
        var parents = new Dictionary<string, string> { [start] = "" };
        var queue = new Queue<string>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var area))
        {
            if (!_areas.TryGetValue(area, out var rules)) continue;
            foreach (var r in rules)
            {
                var next = r.Destination;
                if (r.Hint != null || r.Key is "mausoleum" or "tomb" or "cocoon1" or "cocoon2" or "cocoon3" ||
                    !_visited.Contains(next) || !parents.TryAdd(next, area)) continue;
                if (next == end)
                {
                    var path = new List<string>();
                    for (string at = end; at != start; at = parents[at]) path.Add(at);
                    path.Reverse();
                    return path.ToArray();
                }
                queue.Enqueue(next);
            }
        }
        return [];
    }

    private void TrackInterruption(string area, Rule? previous)
    {
        _localWaypoint = null;
        if (!CampaignArea(area)) return;
        if (_interrupted == null && Field(_area) && _area != area && UnfinishedArea(_area) &&
            ActiveStage?.Home == null && previous?.Destination != area && !InTrial)
        {
            var path = ForwardPath(area, _area);
            if (path.Length > 0 || area.EndsWith("_town", StringComparison.Ordinal) && _area[1] == area[1])
                _interrupted = new(_area, previous?.Key, _step?.Key, path.Length > 0);
        }
        _returnPath = [];
        if (_interrupted is not { } resume || area == resume.Area) return;
        if (!UnfinishedArea(resume.Area) || area[1] != resume.Area[1])
        {
            _interrupted = null;
            return;
        }
        if (!Field(area)) return;
        _returnPath = ForwardPath(area, resume.Area);
        if (_returnPath.Length == 0) _interrupted = null;
        else if (!resume.Backtracking) _interrupted = resume with { Backtracking = true };
    }

    private void ResumeInterruption()
    {
        if (_interrupted is not { } resume || resume.Area != _area) return;
        _interrupted = null;
        _returnPath = [];
        if (resume.Stage != null) _legs.Add(StagePrefix + resume.Stage);
        _pendingTransition = _rules.FirstOrDefault(r => r.Key == resume.Pending && !Done(r) && r.Needs.All(Eligible));
    }

    private void ObserveLocalWaypoint(Vec player, IReadOnlyList<Dot> entities)
    {
        foreach (var e in entities)
        {
            if (e.Grid == Vec.Zero || e.Id == 0 || !CheckpointKind(e.Metadata, out var wp) || !wp) continue;
            if (_localWaypoint is not { } last || last.Id == e.Id ||
                Vec.DistanceSquared(e.Grid, player) < Vec.DistanceSquared(last.Grid, player))
                _localWaypoint = new(e.Id, e.Metadata, e.Grid);
            if (e.Poi && e.CanTarget == true && Vec.DistanceSquared(player, e.Grid) <= 23 * 23)
                ObserveAvailableWaypoint(_area);
        }
    }

    private Goal? WaypointReturn(Vec player, IReadOnlyList<Mark> marks)
    {
        if (_interrupted is not { Backtracking: true } resume || !UnfinishedArea(resume.Area)) return null;
        bool town = !Field(_area);
        string? zone = town ? resume.Area : _returnPath.LastOrDefault(_waypoints.Contains);
        if (zone == null || !_waypoints.Contains(zone) || ReturnWaypoint(zone) is not { } name) return null;
        var local = _localWaypoint;
        if (local == null && Checkpoints.FirstOrDefault(p => p.IsWaypoint) is { Id: > 0 } saved)
            local = new(saved.Id, "Waypoint", new(saved.X, saved.Y));
        if (local is not { } wp) return null;
        // A jump past multiple entrances saves area loads. For an adjacent
        // destination, prefer a closer known exit over walking back to the pad.
        if (!town && zone == _returnPath[0] && _rules.Any(r => r.Destination == zone &&
                marks.Any(m => TileMatches(r, m) && Vec.DistanceSquared(player, m.Center) <= Vec.DistanceSquared(player, wp.Grid))))
            return null;
        return new(new(_area, zone, TravelStage, [], "returnWaypoint", "entity", wp.Name,
            "Путевая точка → " + name), "e:" + wp.Id, wp.Grid, wp.Id);
    }
}
