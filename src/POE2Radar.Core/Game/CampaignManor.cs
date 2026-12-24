using System.Collections;
using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    private const string ManorStairs = "AreaTransition_Animate";
    private const string ManorElevator = "BossElevatorTransitionDown";
    private const string ManorHuman = "BaronBossHumanForm";
    private const string ManorWolf = "BaronBossCorruptedWolfForm";

    private Poe2Live.TerrainData? _floorTerrain;
    private IReadOnlyList<Poe2Live.Landmark>? _floorMarks;
    private BitArray? _connectedFloor;
    private (Poe2Live.Landmark Tile, Vec Approach, string Key, string Hint)? _floorExit;
    private Goal? _navaliRoom;

    private Goal? NavaliGift(Vec player, IReadOnlyList<Poe2Live.Landmark> marks,
        IReadOnlyList<Poe2Live.EntityDot> entities, Poe2Live.TerrainData? terrain)
    {
        // The returning ship and the surface share the island's area code.
        if (Known("G4_4_3") && entities.Any(e => NameMatches(e.Metadata,"BoatCaptainFemale")
            && e.Grid != Vec.Zero && Vec.Distance(player,e.Grid) < 184)) return null;
        if (FloorGoal(player, marks, entities, terrain) is { } passage) return passage;
        if (_rules.FirstOrDefault(r => r.Key == "navali") is not { } rule) return null;
        foreach (var a in _anchors.Values)
            if (a.Name == "NavaliCorpse")
                return new(rule, "e:" + a.Id, a.Grid, a.Id);
        if (_navaliRoom != null && ReferenceEquals(_floorTerrain, terrain) && ReferenceEquals(_floorMarks, marks))
            return _navaliRoom;
        foreach (var mark in marks)
            if (mark.CuratedName == "Pay respects at end" || mark.Name == "SudokuArena_03")
            {
                var target = mark.Center;
                if (terrain != null && ReferenceEquals(_floorTerrain, terrain) && _connectedFloor != null &&
                    mark.Footprint is { } bounds)
                {
                    if (FloorApproach(terrain, _connectedFloor, bounds, target) is not { } reachable) continue;
                    target = reachable;
                }
                return _navaliRoom = new(rule, "navali:" + mark.Key, target);
            }
        return null;
    }

    private Goal? FloorGoal(Vec player, IReadOnlyList<Poe2Live.Landmark> marks,
        IReadOnlyList<Poe2Live.EntityDot> entities, Poe2Live.TerrainData? terrain)
    {
        const string trialHint = "Испытание предков → Навали";
        if (_area == "G4_4_2")
            foreach (var portal in _anchors.Values)
                if (portal.Name == "AncestorPortal")
                    return new(new(_area, _area, TravelStage, [], "ancestorPortal", "entity", portal.Name, trialHint),
                        "e:" + portal.Id, portal.Grid, portal.Id);
        if (terrain == null) return null;
        int start = Cell(player, terrain.Width, terrain.Height);
        if (start < 0 || terrain.Walkable[start] == 0) return null;
        if (!ReferenceEquals(_floorTerrain, terrain) || !ReferenceEquals(_floorMarks, marks) ||
            _connectedFloor == null || !_connectedFloor[start])
        {
            _floorTerrain = terrain;
            _floorMarks = marks;
            _navaliRoom = null;
            _connectedFloor = ConnectedFloor(terrain, start);
            _floorExit = null;
            foreach (var mark in marks)
            {
                var (key, hint) = _area == "G4_4_2" ? mark switch
                {
                    { Name: "Sinkhole_Quarter_BridgeDown_01" } => ("ancestorPortal", trialHint),
                    _ => ("", "")
                } : _area == "G4_4_1" ? mark switch
                {
                    { Name: "Sinkhole_Surface_QuarterWalkable_01" } => ("eyePassage", "Войдите в проход"),
                    _ => ("", "")
                } : _area == "G3_12" ? mark switch
                {
                    { CuratedName: "Stairs Up" } => ("kopecStairs", KopecAscent),
                    { Name: "ZigguratArena_Flip" } => ("kopec", "Победите Кецули"),
                    _ => ("", "")
                } : mark switch
                {
                    { CuratedName: "Stairs Down" } => ("manorStairs", "Спуститесь по лестнице к Геонору"),
                    { CuratedName: "Throne of the Wolf" } => ("manorElevator", "Спуститесь на лифте к Геонору"),
                    { Name: "ArenaBottom_01" } => ("count", "Победите графа Геонора"),
                    _ => ("", "")
                };
                if (key.Length == 0 || mark.Footprint is not { } bounds ||
                    FloorApproach(terrain, _connectedFloor, bounds, mark.Center) is not { } approach) continue;
                _floorExit = (mark, approach, key, hint);
                break;
            }
        }

        if (_floorExit is not { } exit) return null;
        if (exit.Key == "count")
        {
            foreach (var e in entities)
                if (e.HasLife && e.IsAlive && (NameMatches(e.Metadata, ManorHuman) || NameMatches(e.Metadata, ManorWolf)) &&
                    Cell(e.Grid, terrain.Width, terrain.Height) is int cell && cell >= 0 && _connectedFloor[cell])
                    return new(new(_area, _area, TravelStage, [], exit.Key, "entity", e.Metadata, exit.Hint),
                        "e:" + e.Id, e.Grid, e.Id);
        }
        else if (exit.Key is not ("kopec" or "ancestorPortal"))
        {
            string marker = exit.Key == "manorElevator" ? ManorElevator : ManorStairs;
            foreach (var a in _anchors.Values)
                if (a.Name == marker && exit.Tile.Footprint!.Value.Contains(a.Grid))
                    return new(new(_area, _area, TravelStage, [], exit.Key, "entity", marker, exit.Hint),
                        "e:" + a.Id, a.Grid, a.Id);
        }
        return new(new(_area, _area, TravelStage, [], exit.Key, "entity", "", exit.Hint),
            _area is "G4_4_1" or "G4_4_2" ? $"passage:{exit.Tile.Key}" :
            _area == "G3_12" ? $"kopec:{exit.Tile.Key}" : $"manor:{exit.Tile.Key}", exit.Approach);
    }

    private static int Cell(Vec position, int width, int height)
    {
        int x = (int)MathF.Floor(position.X), y = (int)MathF.Floor(position.Y);
        return (uint)x < width && (uint)y < height ? y * width + x : -1;
    }

    // The four floors are disconnected on the clearance mask. As with the
    // planner's diagonals, walking between cells always has a cardinal side.
    private static BitArray ConnectedFloor(Poe2Live.TerrainData terrain, int start)
    {
        int width = terrain.Width;
        var seen = new BitArray(terrain.Walkable.Length);
        var pending = new Queue<int>();
        Visit(start);
        while (pending.TryDequeue(out int cell))
        {
            int x = cell % width;
            if (x != 0) Visit(cell - 1);
            if (x + 1 < width) Visit(cell + 1);
            if (cell >= width) Visit(cell - width);
            if (cell + width < seen.Length) Visit(cell + width);
        }
        return seen;

        void Visit(int cell)
        {
            if (seen[cell] || terrain.Walkable[cell] == 0) return;
            seen[cell] = true;
            pending.Enqueue(cell);
        }
    }

    private static Vec? FloorApproach(Poe2Live.TerrainData terrain, BitArray seen,
        Poe2Live.TileFootprint bounds, Vec center)
    {
        Vec? best = null;
        float limit = float.PositiveInfinity;
        for (int y = Math.Max(0, bounds.Top); y < Math.Min(terrain.Height, bounds.Top + bounds.Height); y++)
        for (int x = Math.Max(0, bounds.Left); x < Math.Min(terrain.Width, bounds.Left + bounds.Width); x++)
        {
            if (!seen[y * terrain.Width + x]) continue;
            var point = new Vec(x, y);
            float distance = Vec.DistanceSquared(center, point);
            if (distance >= limit) continue;
            best = point;
            limit = distance;
        }
        return best;
    }
}
