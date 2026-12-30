using Vec = System.Numerics.Vector2;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    // Arena proximity is a navigation hint. Only a live, identified enemy can
    // take over the route, and a fight never awards an item or a rescue.
    private sealed record Encounter(string Name, string Key, string Hint, string? Arena = null,
        string? Drop = null, string? AlternateName = null)
    {
        public bool Matches(string metadata) =>
            NameMatches(metadata, Name) || AlternateName != null && NameMatches(metadata, AlternateName);
    }

    private static readonly Dictionary<string, Encounter> Encounters = new()
    {
        ["G1_2"] = new("UrchinHagBoss", "fight/beira", "Победите Бейру", "beira", "CroneDrop",
            AlternateName: "UrchinHagBossCampaignSTANDALONE"),
        ["G1_6"] = new(Druid, "fight/druid", "Победите Гнилого друида"),
        ["G1_7"] = new("BitterGuyBoss", "fight/lachlann", "Победите Лахланна", "lachlann", "RingOfTheCount"),
        ["G1_13_2"] = new("GuillotineExecutioner", "fight/executioner", "Победите Палача"),
        ["G2_1"] = new("RathbreakerBoss", "fight/rath", "Победите Бурголома"),
        ["G2_4_3"] = new("ForsakenSon", "fight/azarian", "Победите Азариана", "keth", "EssenceOfTheWaterGod"),
        ["G3_5"] = new("ChimeraWetlandsBoss", "fight/chimera", "Победите Химеру → заберите ультиматум", Drop: "UltimatumKeyQuest"),
        ["G3_6_1"] = new("BlackJaw", "fight/blackjaw", "Победите Blackjaw", "blackjaw", "SoulCoreConsumable"),
        ["G3_14"] = new("ViperNapuatzi", "fight/viper", "Победите Вайпер"),
        ["G4_8b"] = new("TwilightOrderGuardBoss", "fight/torvian", "Победите Торвиана", "arastas"),
        ["G4_10"] = new("TwilightOrderOverlord", "fight/benedictus", "Победите Бенедиктуса", "benedictus"),
        ["G5_7"] = new("FallenGodMiniboss_", "fight/phanos", "Победите Фаноса", "phanos"),
        ["G5_13"] = new("EssiePaulius_Paulius", "fight/paulius", "Победите Паулиуса"),
        ["G5_14"] = new("TwilightOrderHighPriestBoss", "fight/nero", "Победите Нерона", "nero"),
        ["G5_15"] = new("TwilightOrderTenderizer", "fight/magnus", "Победите Магнуса", "sicarius"),
        ["G6_2"] = new("AsalaDreamBoss", "fight/asala", "Победите Асалу", "sekhema"),
        ["G6_4"] = new("TavakaiDreamBoss", "fight/tavakai", "Победите Тавакая", "chieftain"),
        ["G6_3"] = new("DreamDoryani", "fight/doryani", "Победите Дориани", "dream")
    };
    private const string RathDown = "rathDefeated", CaravanOpen = "arduraOpen";
    private bool CanBoard => _passed.Contains(CaravanOpen) || _visited.Contains("G2_town");
    private bool AfterRath => _area == "G2_1" && (_passed.Contains(RathDown) || CanBoard);
    private const string Druid = "FungusBehemoth";
    private string? _druidArena;
    internal static bool IsDruid(string metadata) => NameMatches(metadata, Druid);
    private const string Rector = "HeadmasteroftheNine";
    private static int TavakaiPhase(string metadata) =>
        NameMatches(metadata, "KaruiCaptainBoss") ? 1 :
        NameMatches(metadata, "KaruiCaptainBoss_2") ? 2 :
        NameMatches(metadata, "KaruiCaptainBoss_3") ? 3 : 0;

    private Goal? TavakaiGoal(Vec player, IReadOnlyList<Poe2Live.Landmark> marks,
        IReadOnlyList<Dot> entities, Poe2Live.TerrainData? terrain)
    {
        const string second = "local/tavakai2", third = "local/tavakai3";
        int phase = _legs.Contains(third) ? 3 : _legs.Contains(second) ? 2 : 1;
        int previous = phase;
        Dot? live = null;
        bool defeated = false, hallCleared = false;
        // The previous form remains alive in the recording while its successor moves.
        foreach (var e in entities)
        {
            int form = TavakaiPhase(e.Metadata);
            if (form < phase || !e.HasLife) continue;
            if (form == 1 && e.HpCur == 0) hallCleared = true;
            if (form == 3 && e.HpCur == 0) { defeated = true; continue; }
            if (!e.IsAlive || e.Grid == Vec.Zero) continue;
            phase = form;
            live = e;
        }
        if (defeated && !(phase == 3 && live != null))
        {
            _passed.Add("tribe");
            _current = null;
            return null;
        }
        if (hallCleared && live == null && phase == 1) phase = 2;
        if (phase > previous) _legs.Add(phase == 3 ? third : second);
        var rule = new Rule(_area, _area, TravelStage, [], "tribe", "entity", "", "Победите Тавакаи");
        if (live is { } boss) return new(rule, "e:" + boss.Id, boss.Grid, boss.Id);
        if (phase == previous && _current is { Rule.Key: "tribe" } last && last.Rule.Stage == TravelStage)
            return last.EntityId == 0 ? last : last with { Id = "last/tribe", EntityId = 0 };
        foreach (var mark in marks)
        {
            if (mark is not { Name: "ArenaCombined_01", Footprint: { } b }) continue;
            bool horizontal = b.Width > b.Height;
            int length = Math.Max(b.Width,b.Height), width = Math.Min(b.Width,b.Height);
            if (length != 36*23 || width != 18*23) continue;
            // Recorded footprint starts at (2829,690). Hall (3034,897), far end (3501,875).
            var axis = horizontal ? Vec.UnitX : Vec.UnitY;
            var across = horizontal ? Vec.UnitY : Vec.UnitX;
            var origin = new Vec(b.Left,b.Top);
            int Openings(int edge, int outside)
            {
                if (terrain == null) return 0;
                int count = 0;
                for (int i=0; i<width; ++i)
                {
                    var row = origin + across*i;
                    int a = Cell(row + axis*edge,terrain.Width,terrain.Height);
                    int z = Cell(row + axis*outside,terrain.Width,terrain.Height);
                    if (a >= 0 && z >= 0 && terrain.Walkable[a]!=0 && terrain.Walkable[z]!=0) count++;
                }
                return count;
            }
            int low = Openings(0,-1), high = Openings(length-1,length);
            bool reverse = high > low || high == low && Vec.Dot(player-origin,axis) > length/2;
            int offset = phase == 1 ? 205 : 672;
            return new(rule, "tribe/arena", origin + axis*(reverse ? length-offset : offset) + across*(width/2));
        }
        return null;
    }
    private const string DreamArenaEntrance = "TavakaisDream_BossTransition_01";
    private const string DreamDeckLadder = "TavakaisDream_ThickWall_StLadderUp_02";

    private Goal? TavakaiDreamApproach(Vec player, IReadOnlyList<Poe2Live.Landmark> marks,
        Poe2Live.TerrainData terrain)
    {
        int start = Cell(player, terrain.Width, terrain.Height);
        if (start < 0 || terrain.Walkable[start] == 0) return null;
        if (!ReferenceEquals(_floorTerrain, terrain) || _connectedFloor == null || !_connectedFloor[start])
        {
            _floorTerrain = terrain;
            _connectedFloor = ConnectedFloor(terrain, start);
        }

        if (UniqueTile(marks, DreamArenaEntrance) is { Footprint: { } arenaBounds } arena &&
            FloorApproach(terrain, _connectedFloor, arenaBounds, arena.Center) is { } arenaApproach)
        {
            var rule = new Rule(_area, _area, TravelStage, [], "chieftain", "entity", DreamArenaEntrance, "Найдите Тавакая");
            return new(rule, "dream/arena:" + arena.Key, arenaApproach);
        }

        if (UniqueTile(marks, DreamDeckLadder) is not { Footprint: { } deckBounds } ladder ||
            FloorApproach(terrain, _connectedFloor, deckBounds, ladder.Center) is not { } ladderApproach)
            return null;

        var deck = new Rule(_area, _area, TravelStage, [], "tavakaiDeck", "entity", DreamDeckLadder,
            "Поднимитесь на палубу в сне Тавакая");
        return new(deck, "dream/deck:" + ladder.Key, ladderApproach);
    }

    private const string OrianaTreeRoom = "Countess_TreeRoom_01";

    private Goal? OrianaApproach(Step stage, Rule rule, Vec player, IReadOnlyList<Poe2Live.Landmark> marks,
        Poe2Live.TerrainData terrain)
    {
        int start = Cell(player, terrain.Width, terrain.Height);
        if (start < 0 || terrain.Walkable[start] == 0) return null;
        if (!ReferenceEquals(_floorTerrain, terrain) || _connectedFloor == null || !_connectedFloor[start])
        {
            _floorTerrain = terrain;
            _connectedFloor = ConnectedFloor(terrain, start);
        }

        Goal? Approach(string name)
        {
            if (UniqueTile(marks, name) is not { Footprint: { } bounds } tile ||
                FloorApproach(terrain, _connectedFloor, bounds, tile.Center) is not { } target) return null;

            var step = rule with { Key = stage.Key, Hint = stage.Hint, Stage = TravelStage };
            if (stage.Key == "enterDomain" && TileExit(new(step, "t:" + tile.Key, tile.Center), marks) is { } exit)
                return exit;
            return new(step with { Selector = "entity", Match = tile.Name }, "oriana:" + tile.Key, target);
        }

        if (stage.Key == "enterDomain") return Approach(rule.Match);
        return stage.Key is "fightOriana" or "findBeast" ? Approach(rule.Match) ?? Approach(OrianaTreeRoom)
            : Approach(OrianaTreeRoom) ?? Approach(rule.Match);
    }

    // Forward exits in reverse story order. Ascents are return portals at the arrival side.
    private static readonly (string Tile, string Key, string Hint)[] NexusApproaches =
    [
        ("Nexus_BeastArena_01", "fightBeast", "Победите Зверя"),
        ("Nexus_GroundZeroArena_01", "beastApproach", "Подойдите к Зверю"),
        ("Nexus_Boss_Transition_01", "nexusPassage", "Пройдите к арене Зверя"),
        ("Nexus_ThickWall_CcTransitionDown_01", "nexusPassage", "Спуститесь дальше по Нексусу"),
        ("Nexus_ThickWall_CcTransitionDown_New_02", "nexusPassage", "Спуститесь дальше по Нексусу"),
        ("Nexus_ThickWall_CcTransitionDown_New_01", "nexusPassage", "Спуститесь дальше по Нексусу")
    ];

    private Goal? NexusApproach(Vec player, IReadOnlyList<Poe2Live.Landmark> marks, IReadOnlyList<Dot> entities,
        Poe2Live.TerrainData terrain)
    {
        int start = Cell(player, terrain.Width, terrain.Height);
        if (start < 0 || terrain.Walkable[start] == 0) return null;
        if (!ReferenceEquals(_floorTerrain, terrain) || _connectedFloor == null || !_connectedFloor[start])
        {
            _floorTerrain = terrain;
            _connectedFloor = ConnectedFloor(terrain, start);
        }

        foreach (var (name, key, hint) in NexusApproaches)
        {
            if (UniqueTile(marks, name) is not { Footprint: { } bounds } tile) continue;
            var portal = key == "nexusPassage"
                ? entities.FirstOrDefault(e => e.CanTarget == true && NameMatches(e.Metadata, "PortalTransition") &&
                    bounds.Contains(e.Grid))
                : default;
            var aim = portal.Id != 0 ? portal.Grid : tile.Center;
            if (FloorApproach(terrain, _connectedFloor, bounds, aim) is not { } target) continue;
            var rule = new Rule(_area, _area, TravelStage, [], key, "entity", tile.Name, hint);
            return new(rule, "nexus/approach:" + tile.Key, target);
        }
        return null;
    }

    private const string Fighting = "local/fighting", Defeated = "local/defeated";
    private Encounter? _encounter;
    private const string LeitisNpc = "ExecutionerFemaleNPC";
    private const string PrisonerLever = "TortureDevice";
    private const string LeitisRescued = "leitisRescued";
    private bool AfterExecutioner => _area == "G1_13_2" &&
        (_legs.Contains(Defeated) || Known(LeitisRescued));
    internal static bool IsLeitis(string metadata) => NameMatches(metadata, LeitisNpc);

    private bool WantsEncounter(string metadata) => _encounter is { } fight &&
        (fight.Matches(metadata)
            || _area == "G5_13" && NameMatches(metadata, Rector));

    private void BeginFight()
    {
        _legs.Add(Fighting);
        _legs.Remove(Defeated);
    }

    // A distant full-life spawn may be behind a door. Keep the door or
    // arena until the route would otherwise take us past that enemy.
    private static bool LeadsPastFight(string? key) => key is "water" or "aggorat"
        or "excavation" or "terraces" or "square" or "cocoon1" or "cocoon2" or "cocoon3";

    private bool FightingGoal(Vec player, IReadOnlyList<Dot> entities, out Goal? goal)
    {
        goal = null;
        if (_encounter is not { } fight || AfterExecutioner || AfterRath ||
            _area == "G3_5" && Known("UltimatumKeyQuest") ||
            fight.Drop != null && CoveredByPassive(fight.Drop)) return false;
        Dot? alive = null, rector = null;
        bool dead = false, started = _legs.Contains(Fighting);
        var after = Rescue;
        bool advanced = fight.Drop != null && _held.Contains(fight.Drop) ||
            _area == "G1_7" && RequirementKnown("lachlann");
        foreach (var e in entities)
        {
            if (after != null && NameMatches(e.Metadata, after) ||
                fight.Drop != null && IsCampaignItem(e.Metadata) && NameMatches(e.Metadata, fight.Drop))
                advanced = true;
            if (!e.HasLife) continue;
            if (!fight.Matches(e.Metadata))
            {
                if (_area == "G5_13" && e.HpCur > 0 && e.HpCur < e.HpMax && e.Grid != Vec.Zero &&
                    NameMatches(e.Metadata, Rector)) rector = e;
                continue;
            }
            if (e.HpCur == 0) { dead = true; continue; }
            // The Chimera has three simultaneous bodies. A dead one must
            // never override a live one, regardless of enumeration order.
            if (e.HpCur > 0 && e.Grid != Vec.Zero && (alive == null || e.Id < alive.Value.Id)) alive = e;
        }

        if (alive is { } boss)
        {
            // The cemetery boss can be streamed before the two tombs are cleared.
            if (_area == "G1_7" && !started && boss.HpCur == boss.HpMax && (!Known("draven") || !Known("asinia")))
                return false;
            if (_area == "G3_5" && !ChaosOpened && !started && boss.HpCur == boss.HpMax)
                return false;
            if (_area == "G3_6_1" && !started && boss.HpCur == boss.HpMax &&
                !Used(Closest(BossSocket, player))) return false;
            // A streamed full-life Executioner must not displace Renly's tools.
            if (_area == "G1_13_2" && !started && boss.HpCur == boss.HpMax &&
                !RequirementKnown("CraftingBenchTools")) return false;
            // The optional Grim Tangle arena locks on activation. A dormant
            // full-life druid must not divert the waypoint or cemetery route.
            if (fight.Name == Druid && !started && boss.HpCur == boss.HpMax && boss.CanTarget != true)
                return false;
            // As in VisibleGoal, leave distant, undamaged spawns behind their approach leg.
            goal = new(new(_area, _area, TravelStage, [], fight.Key, "entity", fight.Name, fight.Hint),
                "e:" + boss.Id, boss.Grid, boss.Id);
            if (!started && boss.HpCur == boss.HpMax && Vec.DistanceSquared(player, boss.Grid) > 184 * 184)
                return _area == "G4_10"; // Approach the actual spawn without locking combat from afar.
            BeginFight();
            return true;
        }
        if (dead || advanced)
        {
            _druidArena = null;
            _legs.Remove(Fighting);
            _legs.Add(Defeated);
            // All three Rathbreaker bodies share life. A live one wins above.
            if (_area == "G2_1" && dead) _passed.Add(RathDown);
            if (_area == "G4_10" && dead) _passed.Add("benedictus");
            if (fight.Arena != null) _reached.Add(fight.Arena);
            return false;
        }
        if (started)
        {
            // Persist only the pending fight. Coordinates and IDs expire on Enter.
            // A re-used ID must not redirect the line while the boss is absent.
            if (_current is { } last && last.Rule.Key == fight.Key)
                goal = last with { Id = "last/" + fight.Key, EntityId = 0 };
            return true;
        }
        // The ceremony does not prove a separate mandatory kill.
        if (rector is { } target)
            goal = Signal(target, "fight/rector", "Победите ректора");
        return goal != null;
    }
}
