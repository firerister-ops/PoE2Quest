using Vec = System.Numerics.Vector2;
using Mark = POE2Radar.Core.Game.Poe2Live.Landmark;

namespace POE2Radar.Core.Game;

public readonly record struct CampaignSearchArea(Vec Center, float Radius, string Label);

public sealed partial class CampaignGuide
{
    private const string GemCheckpoint = "Checkpoint_VaalWorkshopGem";
    private const string EntranceSocket = "KeyPedestal_Entrance", BossSocket = "KeyPedestal_Boss",
        ExitSocket = "KeyPedestal_Exit", Generator = "MachinariumGeneratorButton";
    private const string StorageRoom = "dungeon_blank_MachinariumStorageDummy";
    public static bool SearchTile(Mark mark) => Path.GetFileNameWithoutExtension(mark.Path) == StorageRoom;

    private readonly Dictionary<string, Anchor> _coreDrops = [];
    private int _coreChange;
    public bool CoreActivated { get; private set; }

    private Goal? GroundCore(Vec player, IReadOnlyList<Poe2Live.EntityDot> entities, Vec socket, string hint)
    {
        foreach (var e in entities)
        {
            if (e.Grid == Vec.Zero || !IsCampaignItem(e.Metadata)) continue;
            var name = Path.GetFileName(e.Metadata);
            if (name.StartsWith("VaalKeyGem", StringComparison.Ordinal) && _drops!.ContainsKey(name) && !_held.Contains(name))
                _coreDrops[name] = new(e.Id, name, e.Grid);
        }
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

    private void ObserveCores(Vec player)
    {
        if (_coreChange == 0) return;
        bool pickup = _coreChange > 0;
        _coreChange = 0;
        if (pickup)
        {
            if (_area == "G3_6_1")
            {
                var point = Closest(GemCheckpoint, player);
                if (point.Id != 0 && Vec.Distance(player, point.Grid) <= 46) _reached.Add(Fixture(point));
            }
            else if (Closest(Generator, player) is { Id: > 0 } wing)
                _reached.Add("found/" + Fixture(wing));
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

    private Goal? MachineGoal(Vec player, IReadOnlyList<Mark> marks, IReadOnlyList<Poe2Live.EntityDot> entities, out string hint)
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
        if (GroundCore(player, entities, socket.Grid, "Подберите малое ядро душ") is { } drop) return drop;
        if (Closest(GemCheckpoint, player, true) is { Id: > 0 } gem)
            return CoreTarget(gem, "smallCore", "Подберите малое ядро душ");
        if (first && marks.Count != 0)
        {
            // The first core can be in either storage wing. Small, isolated
            // filler fragments also occur elsewhere and are not search rooms.
            _wings ??= marks.Where(m => m.TileCount >= 9 && SearchTile(m))
                .Select(m => new CampaignSearchArea(m.Center, 23 * MathF.Sqrt(m.TileCount), "Малое ядро душ ?")).ToArray();
            if (_wings.Length == 2) SearchAreas = _wings;
        }
        return null;
    }

    private Goal? SanctumGoal(Vec player, IReadOnlyList<Mark> marks, IReadOnlyList<Poe2Live.EntityDot> entities, Poe2Live.TerrainData? terrain, out string hint)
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
        if (GroundCore(player, entities, count == 1 ? Closest(Generator, player, true).Grid : Vec.Zero, "Подберите ядро душ") is { } drop) return drop;
        if (terrain != null && generators.Length == 2)
        {
            _wings ??= [OuterWing(terrain, generators[0].Grid, generators[1].Grid),
                        OuterWing(terrain, generators[1].Grid, generators[0].Grid)];
            SearchAreas = _wings.Where((w, i) => w.Radius > 0 && !_reached.Contains("found/" + Fixture(generators[i]))).ToArray();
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
