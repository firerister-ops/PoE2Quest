using Vec = System.Numerics.Vector2;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;
using Mark = POE2Radar.Core.Game.Poe2Live.Landmark;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    // Local offsets from Act V visit POIs, not absolute coordinates across instances.
    // Require one matching room of the recorded size. An observed door takes priority.
    private sealed record OriathPin(string Area, string Tile, int W, int H, int X, int Y, string? Door = null);
    private const string AnimatedGate = "AreaTransition_Animate";
    private const string ToggleGate = "AreaTransition_Animate_Toggleable";
    private static readonly string[] ArenaOnwardWaypoints =
        ["G5_16", "G5_15", "G5_14", "G5_12", "G5_11", "G5_10", "G5_9", "G5_8_1", "G5_7", "G5_5"];
    private const string ArenaTownTransfer = "local/arenaTownTransfer";

    private string? ArenaOnwardWaypoint() => ArenaOnwardWaypoints.FirstOrDefault(_waypoints.Contains);

    private static string ArenaOnwardName(string area) => area switch
    {
        "G5_16" => "Сквер Спасителя",
        "G5_5" => "Площадь Покровителей",
        _ => ReturnWaypoint(area)!
    };

    private static string ArenaPortalHint(string area) => "Через портал к путевой точке → " + ArenaOnwardName(area);

    private Goal? ArenaOnwardGoal(Vec player, IReadOnlyList<Mark> marks, IReadOnlyList<Dot> entities, Poe2Live.TerrainData? terrain)
    {
        var onward = ArenaOnwardWaypoint();
        var goal = onward != null
            ? OriathPoint("arenaOnwardWaypoint", "Путевая точка → " + ArenaOnwardName(onward), marks)
            : OriathPoint("arenaOnwardExit", "Вернитесь на Площадь Покровителей", marks);
        if (terrain == null) return _legs.Contains(ArenaTownTransfer) ? null : goal;
        int start = Cell(player, terrain.Width, terrain.Height);
        if (start < 0 || terrain.Walkable[start] == 0) return _legs.Contains(ArenaTownTransfer) ? null : goal;
        if (!ReferenceEquals(_floorTerrain, terrain) || _connectedFloor == null || !_connectedFloor[start])
        {
            _floorTerrain = terrain;
            _connectedFloor = ConnectedFloor(terrain, start);
        }

        Vec? Approach(Vec point)
        {
            const int radius = 12;
            int x = (int)point.X, y = (int)point.Y;
            return FloorApproach(terrain, _connectedFloor, new(x-radius, y-radius, 2*radius+1, 2*radius+1), point);
        }

        if (goal != null && Approach(goal.Grid) != null)
        {
            _legs.Remove(ArenaTownTransfer);
            return goal;
        }
        if (onward != null && goal != null)
        {
            _legs.Add(ArenaTownTransfer);
            return null;
        }
        if (onward != null && _legs.Contains(ArenaTownTransfer)) return null;
        foreach (var e in entities)
        {
            if (!NameMatches(e.Metadata,"AreaTransitionNoLift_Bottom") || e.CanTarget != true || e.Grid == Vec.Zero ||
                Approach(e.Grid) is not { } approach) continue;
            var rule = new Rule(_area,_area,TravelStage,[], "arenaExitLift","entity", e.Metadata,"Поднимитесь из арены");
            return new(rule, "oriath/arenaExitLift", approach);
        }
        return goal;
    }

    private bool VeronicaPending =>
        !RequirementKnown("CyclopsBossDrop") && !Known("veronica") && !RewardObserved("veronica");

    private Step PlazaStage()
    {
        var quest = VeronicaPending ? "Dear Veronica" : Siege;
        if (_step is { } stage && stage.Quest == quest) return stage;
        var key = VeronicaPending ? "grandArena" : "findPantheon";
        return Stages["G5_5"].First(s => s.Key == key);
    }

    private string? VeronicaWaypoint()
    {
        if (!VeronicaPending) return null;
        if (_area == "G5_5")
            return _step?.Key is not ("plazaSummon" or "plazaCedrus") && _waypoints.Contains("G5_6") ? "G5_6" : null;
        if (_area != "G5_town" || _legs.Contains("viaPortal") ||
            ResumeFromTown && _waypoints.Contains(_origin)) return null;
        if (_waypoints.Contains("G5_6")) return "G5_6";
        return _waypoints.Contains("G5_5") ? "G5_5" : null;
    }

    private static string VeronicaWaypointName(string area) =>
        area == "G5_6" ? "Великая арена" : "Площадь Покровителей · Вероника";

    private static readonly string[] EstateSearchTiles =
    [
        "ThinWall_Door_01", "ThinWall_Door_02", "ThinWall_Door_Empty_01", "UnderBalcony_St_02",
        "ThickWall_StAltar_01", "ThickWall_StShrine_01", "ThickWall_StBookshelf_01"
    ];

    public static bool EstateSearchTile(string name) => EstateSearchTiles.Contains(name);

    private static (Mark Lower, Mark Upper)? EstateStairs(IReadOnlyList<Mark> marks) =>
        UniqueTile(marks, "GrandStaircase_Lower_01") is { } lower &&
        UniqueTile(marks, "GrandStaircase_Upper_01") is { } upper &&
        Vec.DistanceSquared(lower.Center, upper.Center) > 92 * 92 ? (lower, upper) : null;

    private static bool OnUpperEstateFloor(Vec point, (Mark Lower, Mark Upper) stairs) =>
        Vec.Dot(point - (stairs.Lower.Center + stairs.Upper.Center) / 2, stairs.Upper.Center - stairs.Lower.Center) > 0;

    private CampaignSearchArea[] EstateBustSearch(Vec player, IReadOnlyList<Mark> marks)
    {
        const string label = "Ищите бюст";
        const float padding = 4 * 23;
        var checkpoints = _anchors.Values.Where(a => a.Name == "Checkpoint_DominusBusts" &&
            !_rules.Any(r => r.Match.StartsWith("KeyBustDispenser", StringComparison.Ordinal) && Known(r.Key) &&
                _anchors.Values.Any(b => b.Name == r.Match && Vec.DistanceSquared(a.Grid, b.Grid) <= 46 * 46)))
            .Select(a => a.Grid).Distinct().ToArray();
        if (EstateStairs(marks) is not { } stairs)
            return checkpoints.Select(p => new CampaignSearchArea(p, padding, label)).ToArray();

        var (lower, upper) = stairs;
        var axis = Vec.Normalize(upper.Center - lower.Center);
        var side = new Vec(-axis.Y, axis.X);
        bool upperFloor = OnUpperEstateFloor(player, stairs);
        var floor = upperFloor ? upper.Center : lower.Center;
        bool OnFloor(Vec p) => OnUpperEstateFloor(p, stairs) == upperFloor;
        var candidates = marks.Where(m => EstateSearchTile(m.Name))
            .Select(m => m.Center + new Vec(11.5f)).Where(OnFloor).ToArray();
        var areas = new List<CampaignSearchArea>();
        foreach (int sign in new[] { -1, 1 })
        {
            bool InWing(Vec p) => sign * Vec.Dot(p - floor, side) > 0;
            var observed = checkpoints.Where(p => OnFloor(p) && InWing(p)).ToArray();
            if (observed.Length > 0)
            {
                areas.AddRange(observed.Select(p => new CampaignSearchArea(p, padding, label)));
                continue;
            }
            var wing = candidates.Where(p => InWing(p) && MathF.Abs(Vec.Dot(p - floor, side)) > 2 * 23).ToArray();
            if (wing.Length == 0) continue;
            var center = (wing.Aggregate(Vec.Min) + wing.Aggregate(Vec.Max)) / 2;
            areas.Add(new(center, wing.Max(p => Vec.Distance(center, p)) + padding, label));
        }
        return areas.ToArray();
    }
    private static readonly Dictionary<string, OriathPin> OriathPoints = new()
    {
        ["slums"] = new("G5_town","Town_GateHouse_Upper_Right_01",414,552,285,384,AnimatedGate),
        ["thrax"] = new("G5_6","ArenaArena_01",207,345,69,172),
        ["arenaOnwardWaypoint"] = new("G5_6","ArenaLobby_03",552,483,252,291,"Waypoint"),
        ["arenaOnwardExit"] = new("G5_6","ArenaLobby_03",552,483,214,243,AnimatedGate),
        ["templeApproach"] = new("G5_7","Temple_of_Innocence",345,759,181,194),
        ["innocence"] = new("G5_7","Temple_of_Innocence",345,759,172,706),
        ["hallowed"] = new("G5_7","Temples_Exit_01",207,207,102,148,AnimatedGate),
        ["crypt"] = new("G5_8_1","Crypt_Transition_01",276,276,85,103,AnimatedGate),
        ["gardens"] = new("G5_8_1","GardenEntrance_01",276,276,122,137,AnimatedGate),
        ["cryptReturn"] = new("G5_8_2","CryptEntrance_01",276,207,245,101,AnimatedGate),
        ["cryptTalk"] = new("G5_8_2","CryptEntrance_01",276,207,-7,113),
        ["blightCore"] = new("G5_8_2","BlightCore01",115,46,52,22),
        ["estates"] = new("G5_9","EstatesEntrance_01",207,138,103,112,AnimatedGate),
        ["estatesGate"] = new("G5_10","metatile_03",345,138,197,-50),
        ["templar"] = new("G5_10","EstatesDominusEntrance_01",345,345,279,172,AnimatedGate),
        ["estateElwynian"] = new("G5_11","GrandStaircase_Lower_01",161,69,57,-8),
        ["local/upstairs"] = new("G5_11","GrandStaircase_Lower_01",161,69,80,14,AnimatedGate),
        ["local/downstairs"] = new("G5_11","GrandStaircase_Upper_01",161,69,80,45,AnimatedGate),
        ["meetDining"] = new("G5_11","DiningArena",161,207,58,80),
        ["fightSiro"] = new("G5_11","DiningArena",161,207,79,55),
        ["undercroft"] = new("G5_11","DiningArena",161,207,80,120,AnimatedGate),
        ["den"] = new("G5_12","Tunnel_to_Den_Transition_01",138,69,66,33,ToggleGate),
        ["cradle"] = new("G5_12","Tunnels_CradleTransition_02",207,161,124,67,AnimatedGate),
        ["denReturn"] = new("G5_4","Den_to_Tunnels_Exit_03",23,69,17,34,ToggleGate),
        ["armandoRoom"] = new("G5_4","Den_PleasureDaddy_02",345,345,172,168),
        ["cradleExplore"] = new("G5_13","Cradle_Entrance_01",391,391,295,254),
        ["cradleArena"] = new("G5_13","Cradle_boss_upper_01",345,506,195,316,"AreaTransition_Arena"),
        ["reachSarcophagus"] = new("G5_13","Cradle_boss_lower_01",345,506,194,444),
        ["procession"] = new("G5_13","ThickWall_BossEntrance_01",115,115,55,58,AnimatedGate),
        ["nero"] = new("G5_14","AbyssWalkway_Boss_01",207,276,101,35),
        ["terraces"] = new("G5_14","Procession_Exit_01",276,138,171,115,AnimatedGate),
        ["magnusApproach"] = new("G5_15","AltGT_DomesLookoutTower_01",207,207,132,69),
        // Player approach when the exit appeared. The lever itself was not in the POI feed.
        ["openSeaGate"] = new("G5_15","AltGT_DomesLookoutTower_01",207,207,120,98),
        ["square"] = new("G5_15","AltGT_DomesLookoutTower_01",207,207,74,20,AnimatedGate),
        ["lumerius"] = new("G5_16","OriathSquare_Arena",759,552,379,241)
    };

    private Goal? OriathPoint(string key, string? hint, IReadOnlyList<Mark> marks)
    {
        var pin = key switch
        {
            "findThrax" => "thrax",
            "templeSummon" => "templeApproach", "templeFollow" => "innocence",
            "estatesSummon" or "estatesCedrus" => "estatesGate",
            "enterTombs" => "hallowed", "summonElwynian" => "cryptTalk",
            "estatesApproach" or "enterEstate" => "templar", "dining" => "meetDining",
            "cradleSummon" or "cradleCedrus" => "cradleExplore",
            "essie" or "sarcophagus" or "cradleTalk" or "cradleMentor" or "finalInnocence" => "reachSarcophagus",
            "toProcession" => "procession", "fightNero" => "nero", "enterTerraces" or "afterNero" => "terraces",
            "sicarius" or "findSeaGate" or "fightMagnus" or "seaSpeech" => "magnusApproach",
            "seaGate" => "openSeaGate", "enterSquare" => "square", "fightLumerius" or "squareApproach" => "lumerius", _ => key
        };
        if (!OriathPoints.TryGetValue(pin, out var p) || p.Area != _area) return null;
        var tile = UniqueTile(marks, p.Tile);
        if (pin == "estatesGate" && tile?.Footprint is not {Left:621,Top:2691}) return null;
        var rule = new Rule(_area, _area, TravelStage, [], key, "entity", p.Door ?? p.Tile, hint);
        Vec? approach = tile?.Footprint is { } b && b.Width == p.W && b.Height == p.H
            ? new Vec(b.Left + p.X + .5f, b.Top + p.Y + .5f) : null;
        if (p.Door != null)
        {
            Anchor? gate = null;
            foreach (var a in _anchors.Values)
            {
                if (a.Name != p.Door) continue;
                if (tile?.Footprint is { } room && !room.Contains(a.Grid)) continue;
                if (tile == null && key is not ("slums" or "denReturn" or "cradleArena" or "toProcession" or "arenaOnwardWaypoint")) continue;
                if (tile is { Footprint:null } m && Vec.Distance(m.Center, a.Grid) > 138) continue;
                if (gate != null) { gate = null; break; }
                gate = a;
            }
            if (gate is { } exit) return new(rule, "e:" + exit.Id, exit.Grid, exit.Id);
        }
        return approach is Vec target ? new(rule, "oriath/" + key, target) : null;
    }

    public bool OriathAuxiliary(string name) => name is "Town_GateHouse_Upper_Right_01" or "Temple_of_Innocence"
        or "CryptEntrance_01" or "metatile_03" or "Den_to_Tunnels_Exit_03" or "Cradle_Entrance_01"
        or "Cradle_boss_upper_01" or "Cradle_boss_lower_01" || OriathFeature(_area,name) is not (null or "grandArena" or "thrax");

    private static string? OriathFeature(string area, string name)
    {
        bool Has(string part) => name.Contains(part, StringComparison.OrdinalIgnoreCase);
        bool exit = Has("Exit") || Has("Transition") || Has("Entrance");
        return area switch
        {
            "G5_2" when exit && (Has("Cistern") || Has("Exit")) => "cistern",
            "G5_3_1" when name.Equals("waterwheel_landmark", StringComparison.OrdinalIgnoreCase) => "nests",
            "G5_3_1" when Has("Boss") || Has("RatKing") => "vermin",
            "G5_3_1" when exit && (Has("Plaza") || Has("Exit")) => "plaza",
            "G5_5" when exit && Has("Arena") => "grandArena",
            "G5_5" when exit && (Has("Pantheon") || Has("Temple")) => "pantheon",
            "G5_6" when name.Equals("ArenaArena_01", StringComparison.OrdinalIgnoreCase) => "thrax",
            _ => null
        };
    }

    private Goal? OriathFallback(Step s, IReadOnlyList<Mark> marks)
    {
        if (OriathPoint(s.Key, s.Hint, marks) is { } pin) return pin;
        if (_area is not ("G5_2" or "G5_3_1" or "G5_5" or "G5_6")) return null;
        string feature = s.Key switch
        {
            "findCistern" => "cistern", "afterVermin" => "plaza", "findPantheon" => "pantheon",
            "findWheel" or "findBlockage" => "nests",
            "enterGrandArena" or "plazaSummon" or "plazaCedrus" => "grandArena",
            "findThrax" => "thrax", "findPlaza" => "vermin", _ => s.Key
        };
        var matches = marks.Where(m => OriathFeature(_area, m.Name) == feature).Take(2).ToArray();
        if (matches.Length == 0 && s.Key == "findPlaza")
            matches = marks.Where(m => OriathFeature(_area,m.Name) == "plaza").Take(2).ToArray();
        var rule = new Rule(_area,_area,TravelStage,[],s.Key,"entity",AnimatedGate,s.Hint);
        if (feature is "cistern" or "plaza" or "pantheon" or "grandArena")
        {
            var exits = _anchors.Values.Where(a => a.Name == AnimatedGate &&
                matches.Any(m => m.Footprint?.Contains(a.Grid) == true)).Take(2).ToArray();
            if (exits is [var gate]) return new(rule,"e:"+gate.Id,gate.Grid,gate.Id);
        }
        return matches is [var tile] ? new(rule with { Selector="tile" },"t:"+tile.Key,tile.Center) : null;
    }

    private Goal? OriathStage(Step s, Vec player, IReadOnlyList<Mark> marks, IReadOnlyList<Dot> entities)
    {
        if (_area == "G5_5" && s.Key == "grandArena" && _step?.Quest != "Dear Veronica")
        {
            var summons = entities.Where(e => NameMatches(e.Metadata, "SummonAlly") && e.CanTarget == true && e.Grid != Vec.Zero)
                .DistinctBy(e => e.Id).Take(2).ToArray();
            if (summons is [var summon]) return Signal(summon, "plazaSummon", "Позовите Седруса у Великой арены");
        }
        if (s.Key is "cradleArena" or "ceremony" or "reachSarcophagus" or "essie" &&
            UniqueTile(marks,"Cradle_boss_lower_01")?.Footprint is { } lower)
        {
            if (!lower.Contains(player))
                return OriathPoint("cradleArena", "Спуститесь в зал церемонии", marks);
            if (s.Key == "cradleArena")
                return OriathPoint("reachSarcophagus", "Подойдите к саркофагу", marks);
        }
        if (s.Key == "takeVeronica") return VisibleGoal(player,entities);
        if (s.Key == "openSeaGate")
            foreach (var e in entities)
                if (e.CanTarget == true && e.Grid != Vec.Zero && e.Metadata.Contains("Lever",StringComparison.OrdinalIgnoreCase) &&
                    UniqueTile(marks,"AltGT_DomesLookoutTower_01")?.Footprint is { } tower && tower.Contains(e.Grid))
                    return Signal(e,s.Key,s.Hint!);
        if (s.Key is "thrax" or "vermin" or "fightNero" or "fightMagnus" or "fightLumerius" or "fightSiro")
        {
            foreach (var e in entities)
                if (e.HasLife && e.IsAlive && e.Grid != Vec.Zero && s.Names.Any(n => NameMatches(e.Metadata,n)))
                    return new(new(_area,_area,TravelStage,[],s.Key,"entity",e.Metadata,s.Hint),"e:"+e.Id,e.Grid,e.Id);
            if (_current?.Rule.Key == s.Key && _current.EntityId != 0) return _current;
        }
        if (s.Key is "introCedrus" or "followCedrus" or "introHooded" or "estatesGate" or "estatesCedrus" or "estatesSummon"
            or "squareMentor" or "estateElwynian" or "templeFollow" or "cradleArena" or "cryptTalk" or "summonElwynian")
        {
            foreach (var e in entities)
                if (e.Grid != Vec.Zero && s.Names.Any(n => NameMatches(e.Metadata,n)))
                    return new(new(_area,_area,TravelStage,[],s.Key,"entity",e.Metadata,s.Hint),"e:"+e.Id,e.Grid,e.Id);
            if (_current?.Rule.Key == s.Key && _current.EntityId != 0) return _current;
        }
        return null;
    }

    // When the tracker is hidden the arena entrance is on a different floor
    // from the sarcophagus and the exit to the Procession Hall.
    private Goal? CradleApproach(Vec player, IReadOnlyList<Mark> marks)
    {
        if (_legs.Contains(Defeated) || _step != null ||
            UniqueTile(marks,"Cradle_boss_lower_01")?.Footprint is not { } lower) return null;
        if (lower.Contains(player)) _legs.Add("local/cradleLower");
        return _legs.Contains("local/cradleLower")
            ? OriathPoint("reachSarcophagus","Подойдите к саркофагу",marks)
            : OriathPoint("cradleArena","Найдите зал церемонии",marks);
    }

    private void ObserveOriathFight(IReadOnlyList<Dot> entities)
    {
        var fight = _area switch
        {
            "G5_3_1" => ("RatKing","vermin","afterVermin"),
            "G5_6" => ("CyclopsBoss_","thrax","takeVeronica"),
            "G5_11" when _step?.Key is null or "searchBusts" or "meetDining" or "placeBusts" or "fightSiro" =>
                ("GemlingBoss","fightSiro","undercroft"),
            "G5_14" when _step?.Key == "fightNero" => ("TwilightOrderHighPriestBoss","fightNero","afterNero"),
            "G5_15" when _step != null => ("TwilightOrderTenderizer","fightMagnus","openSeaGate"),
            "G5_16" => ("LumeriusBoss","fightLumerius","witnessOriana"),
            _ => default
        };
        if (fight.Item1 == null) return;
        bool dead = false, living = false;
        foreach (var e in entities)
        {
            if (!e.HasLife || !(NameMatches(e.Metadata,fight.Item1) || _area == "G5_6" && NameMatches(e.Metadata,"CyclopsBoss"))) continue;
            if (e.IsAlive)
            {
                living = true;
                bool siroReady = fight.Item2 == "fightSiro" && e.CanTarget == true && e.Grid != Vec.Zero;
                if (_step?.Key != fight.Item2 && (siroReady || e.HpCur < e.HpMax ||
                    _step?.Key is "findThrax" or "findPlaza" or "seaSpeech" or "squareApproach"))
                {
                    var active = Stages[_area].First(s => s.Key == fight.Item2);
                    ObserveStage(active.Quest,active.En);
                    return;
                }
                if (fight.Item2 != "fightSiro") return;
                continue;
            }
            dead = true;
        }
        if (living || !dead || (_step?.Key != fight.Item2 && !(fight.Item2 == "fightSiro" && _step?.Key == "placeBusts")))
            return;
        var next = Stages[_area].First(s => s.Key == fight.Item3);
        ObserveStage(next.Quest,next.En);
    }
}
