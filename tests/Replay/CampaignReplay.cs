using System.Globalization;
using System.IO;
using System.Text.Json;
using POE2Radar.Core.Game;
using POE2Radar.Core.Pathfinding;
using POE2Radar.Overlay;
using Path = System.IO.Path;
using V = System.Numerics.Vector2;
using static RecordedScene;

internal sealed class CampaignReplay(TextWriter output, string profile)
{
    private readonly CampaignGuide _guide = new();
    private readonly PathPlanner _planner = new();
    private int _visits, _ticks, _actTicks, _targets, _legs, _sampled, _exact, _grids, _gridLines;

    public static IEnumerable<string> Runs(string root)
    {
        if (File.Exists(Path.Combine(root, "timeline.jsonl"))) return [root];
        // Last three columns are session, timeline and line. The area name may contain a comma.
        return File.ReadLines("research/campaign/visits.csv").Skip(1).Select(line =>
        {
            var fields = line.Split(',');
            return Path.Combine(root, fields[^3], fields[^2]);
        }).Distinct();
    }

    public void Run(IEnumerable<string> runs)
    {
        _guide.SelectCharacter("Replay", "Recorded");
        output.WriteLine("visit,visit_id,area,line,utc,objective,player_x,player_y,goal_x,goal_y,event,sampled,exact_mask,terrain,terrain_utc,terrain_hash,terrain_end_x,terrain_end_y,sampled_offset,exact_mask_offset,observed_at,area_scope,tile,tile_count,closest_axis_gap,closest_distance");
        foreach (var run in runs) ReadRun(run);
        Console.WriteLine($"visits={_visits} ticks={_ticks} actTicks={_actTicks} targets={_targets} restartDifferences=0");
        Console.WriteLine($"legs={_legs} sampledLines={_sampled} exactMaskLines={_exact} terrainQueries={_grids} terrainLines={_gridLines}");
    }

    private void ReadRun(string run)
    {
        var terrain = new TerrainArchive(run);
        Visit? current = null;
        int line = 0;
        foreach (var raw in File.ReadLines(Path.Combine(run, "timeline.jsonl")))
        {
            line++;
            using var document = JsonDocument.Parse(raw);
            var frame = document.RootElement;
            var kind = Text(frame, "kind");
            if (!Guid.TryParse(Text(frame, "visitId"), out var id)) continue;
            if (kind == "visit-start")
            {
                if (current != null) Finish(current, terrain);
                string area = Text(frame, "areaId"), scope = Text(frame, "areaScope");
                var instance = uint.Parse(scope.AsSpan(0, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                var resumed = new CampaignGuide(profile)
                {
                    ProgressError = (action, error) => throw new InvalidDataException($"Replay profile {action} failed", error)
                };
                resumed.SelectCharacter("Replay", "Recorded");
                _guide.Enter(area, instance);
                resumed.Enter(area, instance);
                current = new(++_visits, id, area, scope, new(_guide, area), resumed);
                continue;
            }
            if (current == null || current.Id != id) continue;
            switch (kind)
            {
                case "visit-stop":
                    Finish(current, terrain);
                    current = null;
                    break;
                case "tiles":
                    current.Scene.Tiles(frame);
                    break;
                case "campaign-quests" when Text(frame, "error") == "" &&
                    frame.TryGetProperty("campaignQuests", out var quests):
                    foreach (var step in quests.EnumerateArray())
                    {
                        string quest = Text(step, "Quest"), objective = Text(step, "Objective");
                        _guide.ObserveQuestStep(quest, objective);
                        current.Resumed.ObserveQuestStep(quest, objective);
                    }
                    break;
                case "campaign-quest-items" when Text(frame, "error") == "" &&
                    frame.TryGetProperty("campaignQuestItems", out var items):
                    var bag = items.EnumerateArray().Select(i => Text(i, "metadata"))
                        .Where(CampaignGuide.IsCampaignItem)
                        .Select(m => Path.GetFileName(m)).ToArray();
                    _guide.ObserveItems(bag);
                    current.Resumed.ObserveItems(bag);
                    break;
                case "observation":
                case "manual-movement-position":
                case "boss-sample":
                    if (kind == "observation") current.Scene.Observe(frame);
                    var p = Position(kind == "manual-movement-position" ? frame.GetProperty("movementPosition") : frame);
                    var sample = new MovementSample(frame.GetProperty("utc").GetDateTimeOffset(), p, Text(frame, "playerLife") == "0");
                    var observed = frame.TryGetProperty("observedAt", out var at) && at.ValueKind == JsonValueKind.String
                        ? at.GetDateTimeOffset() : sample.Utc;
                    Step(current, terrain, line, sample, observed);
                    break;
            }
        }
        if (current != null) Finish(current, terrain);
    }

    private sealed record Visit(int Number, Guid Id, string Area, string Scope, RecordedScene Scene, CampaignGuide Resumed)
    {
        public readonly List<MovementSample> Track = [];
        public readonly List<Query> Queries = [];
        public (string? Key, string? Id) LastTarget;
        public TerrainArchive.Entry? LastGrid;
    }

    private sealed record Query(int Line, MovementSample Sample, string Key, V Goal,
        bool First, TerrainArchive.Entry? Grid, DateTimeOffset Observed, Poe2Live.Landmark? Tile);

    private void Step(Visit v, TerrainArchive archive, int line, MovementSample sample, DateTimeOffset observed)
    {
        _ticks++;
        var (marks, entities) = (v.Scene.Marks, v.Scene.Entities);
        string? target = _guide.Next(sample.Player, marks, entities);
        if (target != v.Resumed.Next(sample.Player, marks, entities) ||
            _guide.ObjectiveKey != v.Resumed.ObjectiveKey || _guide.ObjectiveText != v.Resumed.ObjectiveText ||
            _guide.TravelCue() != v.Resumed.TravelCue() ||
            !_guide.SearchAreas.SequenceEqual(v.Resumed.SearchAreas))
            throw new InvalidDataException($"Restart mismatch in visit {v.Number}, line {line}");

        if (v.Area is not ['G', >= '1' and <= '6', '_', ..]) return;
        _actTicks++;
        v.Track.Add(sample);
        var identity = (_guide.ObjectiveKey, target);
        bool first = v.LastTarget != identity;
        v.LastTarget = identity;
        if (target == null) return;
        _targets++;
        // The plugin can write an observation after a newer grid has already been captured.
        var grid = archive.At(v.Id, v.Scope, observed);
        if (!first && grid == v.LastGrid) return;
        v.LastGrid = grid;
        var resolved = QuestSession.Resolve(target, marks, entities);
        var goal = resolved?.Grid ?? _guide.StaticTarget(target)
            ?? throw new InvalidDataException($"Unresolved {target} in visit {v.Number}, line {line}");
        v.Queries.Add(new(line, sample, _guide.ObjectiveKey!, goal, first, grid, observed, resolved?.Tile));
    }

    private void Finish(Visit v, TerrainArchive archive)
    {
        _guide.Enter("", 0);
        v.Resumed.Enter("", 0);
        if (v.Queries.Count == 0) return;
        var mask = new MovementMask(v.Track, v.Queries.Select(q => q.Goal));
        foreach (var q in v.Queries)
        {
            var player = q.Sample.Player;
            string sampled = "", exact = "", sampledOffset = "", exactOffset = "";
            if (q.First)
            {
                _legs++;
                var from = mask.Local(player);
                var to = mask.Local(q.Goal);
                var before = RouteCheck.Plan(_planner, mask.Sampled, from, to);
                var after = RouteCheck.Plan(_planner, mask.Exact, from, to);
                if (before.HasLine) _sampled++;
                if (after.HasLine) _exact++;
                string Offset(RouteCheck route) => route is { X: int x, Y: int y }
                    ? V.Distance(new(x, y), new(to.x, to.y)).ToString("0.##", CultureInfo.InvariantCulture) : "";
                sampledOffset = Offset(before);
                exactOffset = Offset(after);
                sampled = before.Status;
                exact = after.Status;
            }

            var real = new RouteCheck("missing");
            if (q.Grid != null)
            {
                _grids++;
                var terrain = archive.Read(q.Grid);
                var target = v.Area == "G1_1" && q.Key == "river" && q.Tile is { } camp
                    ? new RiverbankApproach().Resolve(camp, terrain, player) : q.Goal;
                real = RouteCheck.Plan(_planner, terrain, ((int)player.X, (int)player.Y),
                    ((int)target.X, (int)target.Y));
                if (real.HasLine) _gridLines++;
            }
            // Observed movement is positive evidence only. A large gap does not prove a wall.
            int? axis = null;
            float closest = float.PositiveInfinity;
            if (q.Tile != null)
                foreach (var sample in v.Track)
                {
                    if (sample.Dead || sample.Player == V.Zero || sample.Utc < q.Sample.Utc) continue;
                    int gap = Math.Max(Math.Abs((int)sample.Player.X - (int)q.Goal.X),
                                       Math.Abs((int)sample.Player.Y - (int)q.Goal.Y));
                    axis = Math.Min(axis ?? int.MaxValue, gap);
                    closest = Math.Min(closest, V.Distance(sample.Player, q.Goal));
                }
            output.WriteLine(string.Join(',', v.Number, v.Id, v.Area, q.Line, q.Sample.Utc.ToString("O"), q.Key,
                (int)player.X, (int)player.Y, (int)q.Goal.X, (int)q.Goal.Y, q.First ? "start" : "grid",
                sampled, exact, real.Status, q.Grid?.Utc.ToString("O"), q.Grid?.Hash, real.X, real.Y,
                sampledOffset, exactOffset, q.Observed.ToString("O"), v.Scope, q.Tile?.Name, q.Tile?.TileCount,
                axis, axis == null ? "" : closest.ToString("0.##", CultureInfo.InvariantCulture)));
        }
    }
}
