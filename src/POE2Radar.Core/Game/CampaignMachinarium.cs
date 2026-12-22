using Vec = System.Numerics.Vector2;
using Mark = POE2Radar.Core.Game.Poe2Live.Landmark;

namespace POE2Radar.Core.Game;

public readonly record struct CampaignSearchArea(Vec Center, float Radius, string Label);

public sealed partial class CampaignGuide
{
    private const string GemCheckpoint = "Checkpoint_VaalWorkshopGem";
    private const string EntranceSocket = "KeyPedestal_Entrance", BossSocket = "KeyPedestal_Boss",
        ExitSocket = "KeyPedestal_Exit", Generator = "MachinariumGeneratorButton";
    // Side rooms are search areas only. The ground item or its own
    // checkpoint is the only evidence for a line to a small core.
    private const string SideDoor = "dungeon_entrance_thin_v01_01";
    private const string Partition = "dungeon_wall_thin_end_v01_02";
    private const string Pillar = "dungeon_wall_thin_pillar_v01_01";
    private const string Ruins = "dungeon_ruin_v02_03";
    private const string Roof = "dungeon_ruinroofshadow_v02_02";
    private const string Column = "dungeon_column_v01_01";
    private const string BayCorner = "dungeon_wall_thin_corner_v01_01";
    private static readonly string[] WorkshopTiles = [SideDoor, Partition, Pillar, Ruins, Roof, Column, BayCorner];
    public static bool SearchTile(Mark mark) => WorkshopTiles.Contains(Path.GetFileNameWithoutExtension(mark.Path));
    private const float WorkshopCell = 23;
    private const string SmallSearch = "Малое ядро душ ?";
    private CampaignSearchArea[]? _workshopRooms;
    private bool _beforeDoor;

    private CampaignSearchArea[] WorkshopRooms(IReadOnlyList<Mark> marks, Anchor entrance, Anchor exit, bool first)
    {
        if (entrance.Id == 0 || exit.Id == 0 || entrance.Grid == exit.Grid || marks.Count == 0) return [];
        if (_workshopRooms != null && first == _beforeDoor) return _workshopRooms;
        _beforeDoor = first;
        var axis = Vec.Normalize(exit.Grid - entrance.Grid);
        var side = new Vec(-axis.Y, axis.X);
        var tiles = marks.Where(SearchTile).ToLookup(m => Path.GetFileNameWithoutExtension(m.Path),
            m => m.Center + new Vec(WorkshopCell / 2));
        var rooms = new List<CampaignSearchArea>();
        if (first)
        {
            // Storage filler is not centred on the pickup. Bound each wing by
            // its actual side doors, excluding the two doors by the waypoint.
            foreach (int sign in new[] { -1, 1 })
            {
                var doors = tiles[SideDoor].Where(p =>
                    Vec.Dot(p - entrance.Grid, axis) <= 3 * WorkshopCell &&
                    sign * Vec.Dot(p - entrance.Grid, side) > 4 * WorkshopCell).ToArray();
                if (doors.Length == 0) continue;
                Vec center = (doors.Aggregate(Vec.Min) + doors.Aggregate(Vec.Max)) / 2;
                rooms.Add(new(center, doors.Max(p => Vec.Distance(center, p)) + 2 * WorkshopCell, SmallSearch));
            }
        }
        else
        {
            // In the recorded hall three cores were beside partition ends,
            // the fourth by paired ruined walls. Avoid isolated decorations.
            bool NearTile(Vec p, string name, float cells) =>
                tiles[name].Any(q => Vec.DistanceSquared(p, q) <= cells * cells * WorkshopCell * WorkshopCell);
            var candidates = tiles[Partition].Where(p => NearTile(p, Roof, 4) || NearTile(p, Pillar, 3))
                .Concat(tiles[Ruins].Where(p => NearTile(p, Roof, 4)))
                // The second layout also had a core in an open column bay
                // between a side door and a roof edge, without a partition end.
                .Concat(tiles[Column].Where(p => NearTile(p, SideDoor, 3) && NearTile(p, Roof, 3) && NearTile(p, BayCorner, 2)))
                .Where(p => Vec.Dot(p - entrance.Grid, axis) > 4 * WorkshopCell)
                .OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
            while (candidates.Count != 0)
            {
                Vec seed = candidates[0];
                var group = candidates.Where(p => Vec.Distance(seed, p) <= 5 * WorkshopCell).ToArray();
                candidates.RemoveAll(p => Vec.Distance(seed, p) <= 5 * WorkshopCell);
                Vec center = (group.Aggregate(Vec.Min) + group.Aggregate(Vec.Max)) / 2;
                var room = new CampaignSearchArea(center, group.Max(p => Vec.Distance(center, p)) + 3 * WorkshopCell, SmallSearch);
                if (!_reached.Contains(RoomKey(room))) rooms.Add(room);
            }
        }
        return _workshopRooms = rooms.ToArray();
    }
    private static string RoomKey(CampaignSearchArea room) => $"jiquani/room/{(int)room.Center.X}/{(int)room.Center.Y}";

    private readonly Dictionary<string, Anchor> _coreDrops = [];
    private int _coreChange;
    public bool CoreActivated { get; private set; }

    private void ObserveGroundCores(IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        foreach (var e in entities)
        {
            if (e.Grid == Vec.Zero || !IsCampaignItem(e.Metadata)) continue;
            var name = Path.GetFileName(e.Metadata);
            if (name.StartsWith("VaalKeyGem", StringComparison.Ordinal) && _drops!.ContainsKey(name) && !_held.Contains(name))
                _coreDrops[name] = new(e.Id, name, e.Grid);
        }
    }

    private Goal? GroundCore(Vec player, Vec socket, string hint)
    {
        // Minimise the trip to the pickup and then to the remaining socket.
        // An extra core behind us is often closer to the player alone.
        var best = _coreDrops.Values.OrderBy(a => Vec.Distance(a.Grid, player) +
            (socket == Vec.Zero ? 0 : Vec.Distance(a.Grid, socket))).FirstOrDefault();
        return best.Id == 0 ? null : CoreTarget(best, "pickup/" + best.Name, hint);
    }
    private bool _coreBagRead;
    private CampaignSearchArea[]? _wings;
    public IReadOnlyList<CampaignSearchArea> SearchAreas { get; private set; } = [];

    private int HeldCores() => _area switch
    {
        "G3_6_1" => _held.Count(i => i is "VaalKeyGem" or "VaalKeyGem2" or "VaalKeyGem3" or "VaalKeyGem4" or "VaalKeyGem5"),
        "G3_6_2" => _held.Count(i => i is "VaalKeyGemMedium" or "VaalKeyGemMedium2" or "VaalKeyGemMedium3" or "VaalKeyGemMedium4"),
        _ => 0
    };

    // Save the location of the fixture, never an entity id. A fresh layout
    // has different sockets. A trip to town can change the instance sequence.
    private static string Fixture(Anchor a) => $"jiquani/{a.Name}/{(int)a.Grid.X}/{(int)a.Grid.Y}";
    private bool Used(Anchor a) => _reached.Contains(Fixture(a));
    private Anchor Closest(string name, Vec player, bool unused = false) =>
        _anchors.Values.Where(a => a.Name == name && (!unused || !Used(a)))
            .OrderBy(a => Vec.DistanceSquared(a.Grid, player)).FirstOrDefault();

    private void ObserveCores(Vec player, IReadOnlyList<Poe2Live.EntityDot> entities, IReadOnlyList<Mark> marks)
    {
        if (_area is not ("G3_6_1" or "G3_6_2")) return;
        // A spare core may stream in while carrying the current one. Keep its
        // position for the next search without interrupting the socket leg.
        ObserveGroundCores(entities);
        if (_coreChange == 0) return;
        bool pickup = _coreChange > 0;
        _coreChange = 0;
        if (pickup)
        {
            if (_area == "G3_6_1")
            {
                var entrance = Closest(EntranceSocket, player);
                if (Used(entrance))
                {
                    var rooms = WorkshopRooms(marks, entrance, Closest(ExitSocket, player), false);
                    foreach (var room in rooms)
                        if (Vec.Distance(room.Center, player) <= room.Radius) _reached.Add(RoomKey(room));
                    _workshopRooms = null;
                }
                var point = Closest(GemCheckpoint, player);
                if (point.Id != 0 && Vec.Distance(player, point.Grid) <= 46) _reached.Add(Fixture(point));
            }
            else if (Closest(Generator, player) is { Id: > 0 } wing)
            {
                // A core in the central hall does not clear either outer wing.
                var other = _anchors.Values.FirstOrDefault(a => a.Name == Generator && a.Grid != wing.Grid);
                if (other.Id != 0 && Vec.Dot(player - wing.Grid, wing.Grid - other.Grid) > 0)
                    _reached.Add("outer/" + Fixture(wing));
            }
            return;
        }
        // Only a decrease between complete observations by the same socket
        // is evidence. Losing sight of it or standing on it proves nothing.
        var socket = _anchors.Values.Where(a => _area == "G3_6_1"
                ? a.Name is EntranceSocket or BossSocket or ExitSocket : a.Name == Generator)
            .OrderBy(a => Vec.DistanceSquared(a.Grid, player)).FirstOrDefault();
        if (socket.Id != 0 && Vec.Distance(player, socket.Grid) <= 46)
            CoreActivated = _reached.Add(Fixture(socket));
    }

    private Goal CoreTarget(Anchor a, string key, string hint) =>
        new(new(_area, _area, TravelStage, [], key, "entity", a.Name, hint), "e:" + a.Id, a.Grid, a.Id);

    private Goal? CoreRoom(IReadOnlyList<Mark> marks, string key, string hint)
    {
        var rule = _rules.Single(r => r.Key == key);
        foreach (var m in marks)
            if (TileMatches(rule, m)) return new(rule with { Hint = hint }, "t:" + m.Key, m.Center);
        return null;
    }

    private Goal? MachineGoal(Vec player, IReadOnlyList<Mark> marks, out string hint)
    {
        var entrance = Closest(EntranceSocket, player);
        var boss = Closest(BossSocket, player);
        var exit = Closest(ExitSocket, player);
        bool bonus = !Known("blackjaw") && !Known("SoulCoreConsumable");
        if (Used(exit) || Known("G3_6_2"))
            return CoreRoom(marks, "sanctum", hint = "Пройдите в святилище Джиквани");
        if (bonus && Used(boss))
        {
            hint = "Победите Blackjaw · +10% огня";
            var gate = Closest("AreaTransition_Animate", boss.Grid);
            if (gate.Id != 0 && Vec.Distance(gate.Grid, boss.Grid) <= 69)
                return CoreTarget(gate, "blackjaw", hint);
            return CoreRoom(marks, "blackjaw", hint);
        }

        bool first = !Used(entrance) && !Used(boss);
        var socket = first ? entrance : bonus ? boss : exit;
        if (HeldCores() > 0)
        {
            hint = first ? "Вставьте ядро · входная дверь" : bonus
                ? "Вставьте ядро · проход к Blackjaw" : "Вставьте ядро · проход в святилище";
            return socket.Id != 0 ? CoreTarget(socket, socket.Name, hint) : null;
        }
        hint = "Ищите малое ядро душ";
        if (GroundCore(player, socket.Grid, "Подберите малое ядро душ") is { } drop) return drop;
        if (Closest(GemCheckpoint, player, true) is { Id: > 0 } gem)
            return CoreTarget(gem, "smallCore", "Подберите малое ядро душ");
        SearchAreas = WorkshopRooms(marks, entrance, exit, first);
        return null;
    }

    private Goal? SanctumGoal(Vec player, IReadOnlyList<Mark> marks, Poe2Live.TerrainData? terrain, out string hint)
    {
        var generators = _anchors.Values.Where(a => a.Name == Generator).DistinctBy(Fixture).ToArray();
        int count = generators.Count(Used);
        if (count >= 2)
            return CoreRoom(marks, "core", hint = "Победите Зикоатля · заберите большое ядро душ");
        if (HeldCores() > 0)
        {
            hint = $"Включите генератор · {count}/2";
            var socket = Closest(Generator, player, true);
            if (socket.Id != 0) return CoreTarget(socket, "generator", hint);
            if (count == 0)
            {
                var room = marks.Where(m => Path.GetFileNameWithoutExtension(m.Path) == "VaalGenerator")
                    .OrderBy(m => Vec.DistanceSquared(m.Center, player)).FirstOrDefault();
                if (room.Center != Vec.Zero)
                    return new(new(_area, _area, TravelStage, [], "generator", "tile", "VaalGenerator", hint),
                        "t:" + room.Key, room.Center);
            }
            return null;
        }
        hint = $"Ищите ядро душ · генераторы {count}/2";
        if (GroundCore(player, count == 1 ? Closest(Generator, player, true).Grid : Vec.Zero, "Подберите ядро душ") is { } drop) return drop;
        if (terrain != null && generators.Length == 2)
        {
            _wings ??= [OuterWing(terrain, generators[0].Grid, generators[1].Grid),
                        OuterWing(terrain, generators[1].Grid, generators[0].Grid)];
            SearchAreas = _wings.Where((w, i) => w.Radius > 0 && !_reached.Contains("outer/" + Fixture(generators[i]))).ToArray();
        }
        return null;
    }

    // Both recorded medium pickups were in the outer wings. Outline the
    // walkable floor beyond each generator, never route to its centre as a gem.
    private static CampaignSearchArea OuterWing(Poe2Live.TerrainData terrain, Vec socket, Vec opposite)
    {
        Vec min = new(float.MaxValue), max = new(float.MinValue);
        for (int y = 0; y < terrain.Height; y += 8)
            for (int x = 0; x < terrain.Width; x += 8)
            {
                if (terrain.Walkable[y * terrain.Width + x] == 0) continue;
                Vec p = new(x, y);
                if (Vec.Dot(p - socket, socket - opposite) <= 0) continue;
                min = Vec.Min(min, p);
                max = Vec.Max(max, p);
            }
        return min.X > max.X ? default : new((min + max) / 2, Vec.Distance(min, max) / 2, "Ядро душ ?");
    }
}
