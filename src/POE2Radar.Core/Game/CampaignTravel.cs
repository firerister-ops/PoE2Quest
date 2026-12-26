using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    // These local legs only fill gaps after the regular story and reward selectors.
    private const int TravelStage = -1;
    private readonly record struct Anchor(uint Id, string Name, Vec Grid);
    private readonly Dictionary<uint, Anchor> _anchors = [];
    private readonly HashSet<string> _legs = [];
    private string[] _travelNames = [];
    private string _origin = "";

    private void ConfigureTravel()
    {
        _travelNames = _area switch
        {
            "G1_4" => ["Waypoint_LongActivationRadius", "AreaTransition_Animate"],
            "G1_6" => ["Waypoint", "AreaTransition_Animate"],
            "G1_5" => ["CheckpointBoss_Rustking", "QuestChestBase", "TheRustKingBoss"],
            "G1_13_2" => [PrisonerLever, LeitisNpc, "AreaTransition_Animate"],
            "G1_15" => [ManorStairs, ManorElevator, ManorHuman],
            "G1_7" or "G1_11" or "G1_12" or "G3_12" or "G5_10" or "G5_15" or "G6_1" => ["AreaTransition_Animate"],
            "G3_2_2" => ["AreaTransition_Animate", "WaterLevelLeverA1", "WaterLevelLeverA2", "WaterLevelLeverA3", "WaterLevelLeverA4",
                "WaterLevelLeverL4", "WaterLevelLeverL6", "WaterLevelLeverL3", "WaterLevelLeverL1", "WaterLevelLeverF3",
                "WaterLevelLever_FinalLever"],
            "G5_7" => ["CedrusPantheon", "InnocenceTemple"],
            "G5_4" => ["DwarvenPipeBoss"],
            "G5_8_2" => ["PrimordialBlightBoss", "AreaTransition_Animate"],
            "G5_11" => ["AreaTransition_Animate", "Checkpoint_DominusBusts", "KeyBustDispenser1", "KeyBustDispenser2",
                "KeyBustDispenser3", "KeyBustDispenser4"],
            "G5_12" => ["AreaTransition_Animate", "AreaTransition_Animate_Toggleable"],
            "G1_town" => ["AreaTransition_Animate", "Renly", "Una", "Waypoint", "MultiplexPortal"],
            "G2_1" => ["MarakethVastiriOutskirts", "AreaTransition_Animate"],
            "G2_town" => ["MarakethMatriarchWalk", "MarakethMatriarchCouncil", "RisuCouncil", "RisuCaravan",
                "MarakethMystic", "HoodedMentorReveal", "MapTable", "ClearSandstorm", "ExitTransition", "Waypoint", "MultiplexPortal"],
            "G2_3" => ["MultiplexPortal", "AreaTransition_Animate", "Checkpoint"],
            "G2_6" => ["MedallionUI"],
            "G3_4" => ["SnakeLadyPotionChest", "AreaTransition_Animate"],
            "G4_5_1" => ["JusticeDoorLocked", "GoddessOfJusticeUI"],
            "G2_3a" => ["AreaTransition_Animate"],
            "G2_7" => ["TitanBoss"],
            "G3_town" => ["Waypoint", "TimePortal", "TimePortalPast", "AreaTransition_Animate",
                "WaypointTimePresent", "WaypointTimePast", "MultiplexPortal", "LowerDoorTransition", "SunkenCityEntrance",
                "AlvaZigguratEncampmentZigguratKeyHeld", "DoryaniZigguratEndgameSequence", "DoryaniZigguratEncampment"],
            "G3_5" => ["ChaosTempleTransition"],
            "G3_6_1" => [GemCheckpoint, EntranceSocket, BossSocket, ExitSocket, "AreaTransition_Animate"],
            "G3_6_2" => [Generator],
            "G3_10_Airlock" => ["Waypoint", "AreaTransition_Animate"],
            "G4_town" => ["BoatCaptainFemale", "BoatCaptainFemaleTavakaiDefeated", "LilyRothsCrewBrawnTownCaptain", "MultiplexPortal", "Dannig", "Waypoint", "KaruiMedicineWomanKingsmarch"],
            "G4_2_1" => ["AreaTransition_Animate"],
            "G4_2_2" => ["CaptainRothBoss", "TujenJourneysEndSummon", "ArenaQuestPortal", "JourneyEndAfflictionDemonBoss"],
            "G4_1_1" => ["ArenaBeastBoss", "AreaTransition_Animate"],
            "G4_1_2" => ["GoblinGiantBoss"],
            "G4_4_3" => ["NavaliHallsOfTheDead"],
            "G4_4_2" => ["ArenaTotem", "AncestorPortal"],
            "G4_4_1" => ["BoatCaptainFemale", "AreaTransition_Animate", "NavaliCorpse"],
            "G4_8a" or "G4_8b" => ["ClericArastas", "TwilightOrderIsland", "ChurchFrontDoor", "ChurchBackDoor", "ChurchForceFieldDoor"],
            "G4_10" => ["PrecursorEntranceDoor", "HoodedMentorDigsite"],
            "G5_1" => ["Cedrus", "AreaTransition_Animate"],
            "G5_town" => ["Waypoint", "MultiplexPortal", "AreaTransition_Animate"],
            "G5_5" => ["AreaTransition_Animate", "SummonAlly"],
            "G5_6" => ["AreaTransition_Animate", "Waypoint", "AreaTransitionNoLift_Bottom"],
            "G5_2" or "G5_3_1" => ["AreaTransition_Animate"],
            "G6_town" => ["HoodedMentorAct6TownStart", "AreaTransition_Animate", "Waypoint", "MultiplexPortal"],
            "G6_2" or "G6_3" or "G6_4" or "G6_5" or "G6_6_1" => ["AreaTransition_Animate"],
            "G6_6_2" => ["DoryaniEndgameTransition", "AreaTransitionEndgameTown", "PortalTransition"],
            _ => []
        };
        if (_area.StartsWith("G5_", StringComparison.Ordinal))
        {
            if (_area == "G5_4") _travelNames = [.. _travelNames, "AreaTransition_Animate_Toggleable"];
            if (_area == "G5_13") _travelNames = [.. _travelNames, "AreaTransition_Arena"];
            foreach (var point in OriathPoints.Values)
                if (point.Area == _area) _tileNames.Add(point.Tile);
        }
        if (_rules.Any(r => DestinationTile(r.Key)) && !_travelNames.Contains("AreaTransition_Animate"))
            _travelNames = [.. _travelNames, "AreaTransition_Animate"];
        switch (_area)
        {
            case "G1_6": _tileNames.Add("IntroArea"); break;
            case "G5_1": _tileNames.UnionWith(["CedrusLedgeFeature_01", "Town_Exit_Lower_02"]); break;
            case "G4_4_1": _tileNames.UnionWith(["Sinkhole_Surface_QuarterWalkable_01", "SudokuArena_03"]); break;
            case "G4_4_2": _tileNames.Add("Sinkhole_Quarter_BridgeDown_01"); break;
            case "G1_15": _tileNames.Add("ArenaBottom_01"); break;
            case "G2_3": _tileNames.UnionWith(["CliffBorderOuter_Transition", "GatesSubcanyonTracks_Long_1"]); break;
            case "G3_3": _tileNames.UnionWith(["RuinedThinwall_End_02", "RuinedThinwall_Tri_06", "RuinedThinwall_End_03_feature"]); break;
            case "G3_6_1": _tileNames.UnionWith(WorkshopTiles); break;
            case "G3_6_2": _tileNames.Add("VaalGenerator"); break;
            case "G3_4": _tileNames.Add("Machinarium_Entrance_01"); break;
            case "G3_2_2": _tileNames.UnionWith(["EntranceBog_02", "WaterWays_to_CarverBog"]); break;
            case "G3_5": _tileNames.UnionWith(["ChimeralJungle_to_ChaosTemple", "JungleWall_Cv_01"]); break;
            case "G5_11":
                _tileNames.UnionWith(["GrandStaircase_Lower_01", "GrandStaircase_Upper_01"]);
                _tileNames.UnionWith(EstateSearchTiles);
                break;
            case "G5_4": _tileNames.Add("Den_PleasureDaddy_02"); break;
            case "G5_8_2": _tileNames.Add("BlightCore01"); break;
            case "G6_town": _tileNames.Add("G6_Town_Main_01"); break;
            case "G6_4": _tileNames.Add(DreamDeckLadder); break;
            case "G6_5": _tileNames.Add(OrianaTreeRoom); break;
            case "G6_6_2": _tileNames.UnionWith(NexusApproaches.Select(p => p.Tile)); break;
            case "G1_town": _tileNames.Add("Encampment_01"); break;
            case "G2_town": _tileNames.UnionWith(["caravan_front_01", "GarukhanShrine"]); break;
            case "G3_town":
                _tileNames.UnionWith(["jungle_town", "UtzaalCity_Transition_Past_01", "jungle_town_waterlowered",
                    "jungle_town_staircase_mid_01", "jungle_town_lower_entrance_01", "SunkenCity_Transition_Present_01",
                    "jungle_town_past_staircase_mid_01", "jungle_town_past_lower_entrance_01"]);
                break;
            case "G4_town": _tileNames.Add("KalguurShip_Town_01_ghost"); break;
            case "G4_2_2": _tileNames.Add("BossArena_02"); break;
            case "G4_1_1": _tileNames.UnionWith(["GoblinTownArena_01","GoblinMinesEntrance_01"]); break;
            case "G4_1_2": _tileNames.Add("GoblinCaveArena_01"); break;
        }
    }

    // The early visit is a waypoint detour. The later one continues to the cemetery.
    private bool EarlyGrelwood => Known("G1_4") && !Known("G1_5") && !Known("G1_7")
        && !Known("rust") && !Known("spikes") && !Known("tree");

    private bool WaypointDetour => _area is "G1_4" or "G1_6" && EarlyGrelwood &&
        (_area == "G1_6" || !Known("grelwoodWaypoint") || !Known("tangleWaypoint"));

    internal static bool IsArenaPortal(string metadata) => NameMatches(metadata, "ArenaQuestPortal");
    private const string HartlinFight = "Победите капитана Хартлина";
    private const string VerisiumPickup = "Подберите веризий для Даннига";

    private void ObserveTravel(Vec player, IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        if (_travelNames.Length == 0) return;
        if (_area == "G1_13_2" && entities.Any(e => IsLeitis(e.Metadata) && e.CanTarget == true))
            _passed.Add(LeitisRescued);
        foreach (var e in entities)
        {
            if (e.Grid == Vec.Zero) continue;
            foreach (var name in _travelNames)
            {
                if (!NameMatches(e.Metadata, name)) continue;
                if (name == "ArenaQuestPortal") break; // Only the current frame can confirm this portal.
                if (name is "CaptainRothBoss" or "ArenaBeastBoss" or "GoblinGiantBoss" or "JourneyEndAfflictionDemonBoss")
                {
                    if (e.HasLife && !e.IsAlive) _passed.Add(name);
                    break;
                }
                if (name is "DwarvenPipeBoss" or "PrimordialBlightBoss")
                {
                    if (e.HasLife && !e.IsAlive) _legs.Add("local/bossDown");
                    break;
                }
                if (name is "TitanBoss" or "TheRustKingBoss" && (!e.HasLife || !e.IsAlive)) break;
                if (name == "WaterLevelLever_FinalLever" && Vec.Distance(player, e.Grid) <= 23)
                {
                    if (e.CanTarget == true) _legs.Add("local/leverReady");
                    if ((e.CanTarget == false && _legs.Contains("local/leverReady")) || e.Opened || e.IconComplete)
                        _passed.Add("drain");
                }
                _anchors[e.Id] = new(e.Id, name, e.Grid);
                break;
            }
        }
        // Persist proximity only to real waypoint objects, never to the tile or a checkpoint.
        if (WaypointDetour)
        {
            bool forest = _area == "G1_4";
            string waypoint = forest ? "Waypoint_LongActivationRadius" : "Waypoint";
            foreach (var a in _anchors.Values)
                if (a.Name == waypoint && Vec.DistanceSquared(player, a.Grid) <= Near * Near)
                    _reached.Add(forest ? "grelwoodWaypoint" : "tangleWaypoint");
        }
        // An empty frame during loading is not evidence that a portal disappeared.
        if (_area.EndsWith("_town", StringComparison.Ordinal) && entities.Any(e =>
            IsTownWaypoint(e.Metadata) && e.Grid != Vec.Zero) &&
            !entities.Any(e => NameMatches(e.Metadata, "MultiplexPortal") && e.Grid != Vec.Zero))
        {
            // The caravan portal leaves the loaded area at the far end of town.
            // Retire it only when its own vicinity is visible again.
            foreach (var portal in _anchors.Values.Where(a => a.Name == "MultiplexPortal" &&
                Vec.Distance(player, a.Grid) <= 8 * 23).ToArray())
                _anchors.Remove(portal.Id);
        }
        // Only a unique portal at the arrival point is evidence of a possible return.
        if (_area.EndsWith("_town", StringComparison.Ordinal) && !_legs.Contains("arrived") &&
            _anchors.Values.Count(a => a.Name == "MultiplexPortal") == 1 &&
            _anchors.Values.Any(a => a.Name == "MultiplexPortal" && Vec.Distance(player, a.Grid) <= Near))
            _legs.UnionWith(["arrived", "viaPortal"]);
        if (_area.EndsWith("_town", StringComparison.Ordinal) && _legs.Contains("viaPortal") && _localWaypoint is { } pad)
            foreach (var portal in _anchors.Values)
                if (portal.Name == "MultiplexPortal" && Vec.Distance(player, portal.Grid) <= Near)
                {
                    // This is an estimate from the observed landing and waypoint.
                    _townWaypointSeconds[_area[1]] = Math.Clamp(Vec.Distance(portal.Grid, pad.Grid) / 30, 1, 25);
                    break;
                }
    }

    private bool CoreWaypoint => _area == "G3_town" && (Known("VaalSoulGem") || _passed.Contains("core"))
        && !Known("G3_2_2") && !Known("drain") && !Known("queen") && !Known("ZigguratDoorKey")
        && !Known("kopec") && !Known("doryani");
    private const string CanalWaypointHint = "Путевая точка → каналы Матлана";
    private bool ReturningFromBog => _area == "G3_town" && _origin == "G3_7" && Known("SpiritDraught2")
        && Known("G3_2_2") && !Known("drain");
    private const string CoreWaypointHint = "Путевая точка → Руины в джунглях";

    private Goal? Travel(Vec player, IReadOnlyList<Poe2Live.Landmark> marks, IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        Anchor? Find(string name, Vec? near = null, float limit = float.PositiveInfinity)
        {
            Anchor? best = null;
            foreach (var a in _anchors.Values)
            {
                if (a.Name != name) continue;
                float distance = Vec.Distance(near ?? player, a.Grid);
                if (distance > limit || (distance == limit && best.HasValue)) continue;
                best = a;
                limit = distance;
            }
            return best;
        }

        Poe2Live.Landmark? Tile(string name)
        {
            foreach (var m in marks)
                if (string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Path.GetFileNameWithoutExtension(m.Path), name, StringComparison.OrdinalIgnoreCase))
                    return m;
            return null;
        }

        Goal? Point(Anchor? a, string key, string? hint = null, float stop = 0)
        {
            if (a is not { } target || _legs.Contains(key)) return null;
            if (stop > 0 && Vec.Distance(player, target.Grid) <= stop)
            {
                _legs.Add(key);
                return null;
            }
            return new(new(_area, _area, TravelStage, [], key, "entity", target.Name, hint),
                "e:" + target.Id, target.Grid, target.Id);
        }

        Goal? Mark(string name, string key, string? hint = null)
        {
            if (Tile(name) is not { } m) return null;
            return new(new(_area, _area, TravelStage, [], key, "tile", name, hint), "t:" + m.Key, m.Center);
        }

        Goal? Descend(string hint, bool past = false)
        {
            string landing = past ? "jungle_town_past_lower_entrance_01" : "jungle_town_lower_entrance_01";
            string middleTile = past ? "jungle_town_past_staircase_mid_01" : "jungle_town_staircase_mid_01";
            string leg = past ? "local/pastStairs" : "local/lowerStairs";
            if (Tile(landing) is { } lower &&
                Vec.Distance(player, lower.Center) <= 46)
                _legs.Add(leg);
            if (Tile(middleTile) is { } middle && Vec.Distance(player, middle.Center) <= 46)
                _legs.Add(leg);
            if (!_legs.Contains(leg) && Mark(middleTile, past ? "pastStairs" : "lowerStairs", hint) is { } down)
                return down;
            return Mark(landing, past ? "pastLanding" : "lowerDoor", hint);
        }

        Goal? Portal(string destination)
        {
            if (!_legs.Contains("viaPortal") || _anchors.Values.Count(a => a.Name == "MultiplexPortal") != 1)
                return null;
            var portal = Find("MultiplexPortal");
            if (portal is not { } p) return null;
            if (Vec.Distance(player, p.Grid) > 23) _legs.Add("returning");
            return _legs.Contains("returning")
                ? Point(p, "returnPortal", (_area == "G5_town" ? "Вернитесь через портал → " : "Проверить портал → ") + destination) : null;
        }

        Goal? SouthExit(string tile)
        {
            if (Tile(tile) is not { } town) return null;
            var south = _anchors.Values.Where(a => a.Name == "AreaTransition_Animate" && a.Grid.Y > town.Center.Y)
                .OrderByDescending(a => a.Grid.Y).FirstOrDefault();
            return south.Id == 0 ? null : Point(south, "southExit");
        }

        Goal? Shrine(string key, string? hint)
        {
            if (Find("HoodedMentorReveal") is { } mentor) return Point(mentor, key, hint);
            if (UniqueTile(marks, "GarukhanShrine") is not { } shrine) return null;
            // Visit 100: the mentor at (378,800) streams in halfway down the ramp.
            // The shrine centroid (368,782) is blocked on the caravan walk grid.
            return new(new(_area, _area, TravelStage, [], key, "entity", "HoodedMentorReveal", hint),
                "shrine:" + shrine.Key, shrine.Center + new Vec(10, 18));
        }

        // Both tracker wordings refer to the same shrine. Approaching it does
        // not complete the dialogue. Asala can still be outside streaming range.
        if (InCaravan && _step is { Key: "caravanShrine" or "caravanRamp" } visit)
            return Shrine(visit.Key, visit.Hint);
        if (InCaravan && _step is { Key: "leaveCaravan" } leave)
            return Point(Find("MarakethMatriarchCouncil"), leave.Key, leave.Hint)
                ?? Mark("caravan_front_01", leave.Key, leave.Hint);

        // Travel to the barrier and sounding the horn both happen in G2_town.
        // The table stays visible at the barrier, well behind the horn interaction.
        if (InCaravan && _step?.Key == "sandstorm")
            return Point(Find("MapTable"), "sandstorm") ?? Mark("caravan_front_01", "sandstorm");
        if (InCaravan && _step?.Key == "useHorn")
            return Point(Find("ClearSandstorm"), "useHorn");

        if (_step is { Key: "openKopec" or "enterKopec" } temple)
            return Point(Find("LowerDoorTransition"), temple.Key, temple.Hint)
                ?? Descend(temple.Hint!);

        // A return portal here goes back to the Sanctum. The Jungle Ruins
        // waypoint is beside the stone altar, beyond the walking entrance.
        if (CoreWaypoint)
            return Point(Find("WaypointTimePresent") ?? Find("Waypoint"), "ruinsWaypoint", CoreWaypointHint);

        // Arastas is already tracked during the optional Eye detour. Keep the
        // observed arrival portal while the player sells loot in Kingsmarch.
        if (_area == "G4_town" && _step?.Key == "toArastas" && _origin is "G4_4_1" or "G4_4_2" &&
            !Known("G4_4_3") && _legs.Contains("viaPortal") &&
            _anchors.Values.Count(a => a.Name == "MultiplexPortal") == 1)
            return Point(Find("MultiplexPortal"), "returnPortal",
                _origin == "G4_4_1" ? "Вернитесь через портал → Око Хинекоры" : "Вернитесь через портал → Залы мёртвых");

        if (_area == "G5_town" && VeronicaWaypoint() is { } veronicaStop &&
            Point(Find("Waypoint"), "veronicaWaypoint", "Путевая точка → " + VeronicaWaypointName(veronicaStop)) is { } veronicaRoute)
            return veronicaRoute;
        if (_area == "G5_town" && _origin == "G5_6" && VeronicaBookReceived &&
            ArenaOnwardWaypoint() is { } onward)
            return Point(Find("Waypoint"), "afterVeronicaWaypoint", "Путевая точка → " + ArenaOnwardName(onward));

        if (ResumeFromTown && _step?.Key is not ("toMawdun" or "toHalani" or "townRisu" or "townAsala" or "toTraitor" or "exitTraitor" or "toDeshar" or "toDreadnought" or "toArastas" or "toNgakanu" or "toOriath"))
        {
            var destination = ReturnWaypoint(_origin);
            // A return portal goes straight to the departure position. A waypoint
            // in that same zone is the shortest alternative by zone transitions.
            if (_legs.Contains("viaPortal") && Find("MultiplexPortal") != null)
            {
                return Portal(destination ?? _origin);
            }
            if (destination != null)
            {
                var waypoint = Find("Waypoint") ?? (_origin is "G3_14" or "G3_16" or "G3_17"
                    ? Find("WaypointTimePast") ?? Find("WaypointTimePresent")
                    : Find("WaypointTimePresent") ?? Find("WaypointTimePast"));
                return Point(waypoint, "resumeWaypoint", "Путевая точка → " + destination);
            }
        }

        switch (_area)
        {
            case "G1_4" when WaypointDetour:
                if (!Known("grelwoodWaypoint"))
                    return Point(Find("Waypoint_LongActivationRadius"), "grelwoodWaypoint")
                        ?? Mark("GrimtangleTransitionDown_02", "grelwoodWaypoint");
                const string cave = "OldForestToGrimTangle_02_metatile";
                if (UniqueTile(marks, cave) is not { } entry) return null;
                return Point(Find("AreaTransition_Animate", entry.Center, 92), "tangleEntrance")
                    ?? Mark(cave, "tangleEntrance");

            case "G1_6" when WaypointDetour:
                var wp = Find("Waypoint");
                if (!Known("tangleWaypoint"))
                    return Point(wp, "tangleWaypoint") ?? Mark("IntroArea", "tangleWaypoint");
                var start = wp?.Grid ?? UniqueTile(marks, "IntroArea")?.Center;
                if (start == null) return null;
                return Point(Find("AreaTransition_Animate", start, 138), "backToGrelwood")
                    ?? Mark("IntroArea", "backToGrelwood");

            case "G1_5":
                if (Known("rust")) return null;
                if (Find("TheRustKingBoss") is { } rust) return Point(rust, "rustBoss");
                // The three quest chests are distinct from their checkpoints. Approaching
                // one only retires that direction, never completes the encounter.
                foreach (var rustChest in _anchors.Values.Where(a => a.Name == "QuestChestBase")
                    .OrderBy(a => Vec.DistanceSquared(a.Grid, player)))
                {
                    var visited = "local/rust/" + rustChest.Id;
                    float distance = Vec.Distance(rustChest.Grid, player);
                    if (distance <= 12) _legs.Add(visited);
                    var departed = visited + "/left";
                    if (_legs.Contains(visited) && distance > 92) _legs.Add(departed);
                    if (!_legs.Contains(departed))
                        return Point(rustChest, "rustChest", "Ржавый король · квестовый объект");
                }
                var checkpoint = Find("CheckpointBoss_Rustking");
                if (checkpoint is { } marker && Find("QuestChestBase", marker.Grid, 8 * 23) != null) return null;
                return Point(checkpoint, "rust", "Ржавый король · отмеченная точка");

            case "G1_13_2" when AfterExecutioner:
                if (!Known(LeitisRescued))
                    return Point(Find(PrisonerLever), "freeLeitis");
                var leitis = Find(LeitisNpc);
                if (leitis is { } prisoner && entities.Any(e => e.Id == prisoner.Id && IsLeitis(e.Metadata)
                    && e.CanTarget == true))
                    return Point(leitis, "speakLeitis", "Поговорите с Лейтис");
                // The village also streams an entrance and the gate at the start of the arena.
                // The manor exit is on the other side of the rescue platform.
                var rescuePlatform = leitis?.Grid ?? Find(PrisonerLever)?.Grid;
                return rescuePlatform is { } stage
                    ? Point(Find("AreaTransition_Animate", stage, 46), "manorAfterLeitis")
                    : null;

            case "G1_town":
                if (Known("count") || Known("G1_15")) return null;
                if (Known("rust") && !Known("tree"))
                    return Point(Find("Renly"), "spikeSmith", "Ренли → шипы", 23)
                        ?? Point(Find("Una"), "spikeUna", "Уна → дерево в Грелвуде", 23)
                        ?? Point(Find("Waypoint"), "grelwood", "Путевая точка → Грелвуд");
                if (_origin is "G1_8" or "G1_9" && _legs.Contains("viaPortal"))
                    return Portal(_origin == "G1_9" && !Known("asinia") ? "гробница Азинии" : "кладбище");
                if (Known("G1_11"))
                    return Point(Find("Waypoint"), "hunting");
                if (_origin == "G1_4" && !Known("rust"))
                    return _legs.Contains("viaPortal") ? Portal("Грелвуд") : Point(Find("Waypoint"), "grelwood");
                return !Known("tree") ? SouthExit("Encampment_01") : null;

            case "G2_1" when AfterRath:
                // The portal lands in this same area. Don't walk back across
                // the desert to a cached NPC while still on Raiders Cliffs.
                var zarka = Find("MarakethVastiriOutskirts");
                var entrance = zarka is { } npc
                    ? Find("AreaTransition_Animate", npc.Grid, 92)
                    : Find("AreaTransition_Animate", player, 184);
                if (entrance is { } gate && zarka != null &&
                    entities.Any(e => e.Id == gate.Id && NameMatches(e.Metadata, gate.Name) && e.CanTarget == true))
                    _passed.Add(CaravanOpen);
                var target = CanBoard ? entrance : zarka;
                return target is { } local && Vec.Distance(player, local.Grid) <= 184
                    ? Point(local, CanBoard ? "ardura" : "vastiriZarka",
                        CanBoard ? "Взойдите на караван Ардура" : "Поговорите с Заркой")
                    : null;

            case "G2_town":
                if (Known("jamanra"))
                {
                    if (!_legs.Contains("caravanMentor") && Find("HoodedMentorReveal") == null)
                        return Known("G3_1") ? null : Shrine("caravanMentor", "Незнакомец → Асала");
                    return Point(Find("HoodedMentorReveal"), "caravanMentor", "Незнакомец → Асала", 23)
                        ?? Point(Find("MarakethMatriarchCouncil"), "actThree");
                }
                if (_origin == "G2_5_2" && !Known("MastodonTusks") && _legs.Contains("viaPortal"))
                    return Portal("Костяные ямы");
                if (_origin == "G2_3" && _legs.Contains("returnGate") && _legs.Contains("viaPortal"))
                    return Portal("ворота Халани");
                if (_origin == "G2_5_2" && Known("G2_4_1") && !Known("water"))
                    return Point(Find("Waypoint"), "backKeth", "Путевая точка → Кет");
                if (!_legs.Contains("zarka") && (_held.Contains("EssenceOfTheWaterGod") || _held.Contains("MastodonTusks")
                    || _origin == "G2_4_3" && Known("water"))
                    && Point(Find("MarakethMystic"), "zarka", "Зарка → карта каравана", 23) is { } mystic)
                    return mystic;
                if (_origin == "G2_1" &&
                    Point(Find("MarakethMatriarchWalk") ?? Find("MarakethMatriarchCouncil"), "asalaCamp", "Асала → карта каравана", 23) is { } asala)
                    return asala;
                if (AwaitingHorn)
                    return Point(Find("MarakethMystic"), "hornZarka", "Зарка → рог Вастири");
                var destination = CaravanDestination();
                var table = Find("MapTable");
                // Many inactive exits share a position. Only a live, enabled exit for
                // the requested area can replace the table. Never cache this decision.
                var leaving = _step?.Key is "exitMawdun" or "exitTraitor";
                if (leaving || _departure == destination.Code)
                {
                    var exits = entities.Where(e => NameMatches(e.Metadata, "ExitTransition") &&
                        e.CanTarget == true && e.Grid != Vec.Zero).DistinctBy(e => e.Grid).Take(2).ToArray();
                    if (exits is [var exit])
                        return Signal(exit, "caravanExit", "Выйдите из каравана → " + destination.Name);
                    if (leaving) return null;
                }
                // Only an approach, never persisted as proof of the conversation.
                // dev.28 also marked "risu" on selecting the map, so use a separate leg.
                if (destination.Code == "G2_2" && !Known("risuTalked") && !Known("G2_2") &&
                    Point(Find("RisuCouncil") ?? Find("RisuCaravan"), "caravanRisu", "Рису → " + PassageName, 23) is { } risu)
                    return risu;
                var direction = "Карта пустыни → " + destination.Name;
                return Point(table, "caravanMap", direction)
                    ?? Mark("caravan_front_01", "caravanMap", direction);

            case "G2_3a": return Point(Find("AreaTransition_Animate"), "caravanReturn", AreaHint(null));
            case "G2_7":
                if (Known("titanDown") || _passed.Contains("ruby") || marks.Count != 0) return null;
                return Point(Find("TitanBoss"), "zalmarath", entities.Any(e => NameMatches(e.Metadata, "TitanBoss") && e.IsAlive)
                    ? "Залмарат → огненный рубин" : "Залмарат · последняя позиция");

            case "G2_3":
                if (Tile("boss_arena") is { } tower && Vec.Distance(player, tower.Center) < 184)
                    _legs.Add("atTower");
                else _legs.Remove("atTower");
                return null;

            case "G3_town":
                if (Known("doryani"))
                {
                    if (Find("DoryaniZigguratEndgameSequence") is { } past && Vec.Distance(player, past.Grid) < 800)
                        return Point(past, "pastDoryani", "Дориани → портал времени", 26)
                            ?? Point(Find("TimePortalPast"), "presentPortal");
                    return Point(Find("DoryaniZigguratEncampment"), "presentDoryani");
                }
                if (Known("kopec"))
                {
                    if (Tile("UtzaalCity_Transition_Past_01") is { } city && Vec.Distance(player, city.Center) < 1100)
                        return Point(Find("AreaTransition_Animate", city.Center, 138), "utzaal", "Выход в Утзаал")
                            ?? Descend("Выход в Утзаал", past: true);
                    return Point(Find("TimePortal"), "timePortal");
                }
                if (Known("ZigguratDoorKey") || Known("queen"))
                {
                    if (!_legs.Contains("idolAlva"))
                    {
                        const string hint = "Альва → храм Копек";
                        var alva = Find("AlvaZigguratEncampmentZigguratKeyHeld");
                        if (alva == null && Known("ZigguratDoorKey")) return Descend(hint);
                        if (Point(alva, "idolAlva", hint, 23) is { } idolTarget) return idolTarget;
                    }
                    return Point(Find("LowerDoorTransition"), "kopecDoor", "Вход в храм Копек")
                        ?? Descend("Вход в храм Копек");
                }
                if (Known("drain"))
                {
                    const string stairs = "Спуск к Затопленному городу";
                    if (!_legs.Contains("lowerDoor") && Find("LowerDoorTransition") == null && Find("SunkenCityEntrance") == null)
                        return Descend(stairs);
                    return Point(Find("LowerDoorTransition"), "lowerDoor", stairs, 23)
                        ?? Point(Find("SunkenCityEntrance"), "cityEntrance", "Войти в Затопленный город")
                        ?? Mark("SunkenCity_Transition_Present_01", "cityEntrance", "Войти в Затопленный город");
                }
                if (_origin == "G3_2_1" && _legs.Contains("viaPortal") && !Known("sanctum"))
                    return Portal("Заражённые пустоши");
                if (_origin == "G3_4" && !VenomCollected) return Portal("склепы");
                if (_origin == "G3_6_1" && !Known("sanctum")) return Portal("Машинариум Джиквани");
                if (Known("G3_2_2")) return Point(Find("WaypointTimePresent") ?? Find("Waypoint"), "canalWaypoint", CanalWaypointHint);
                return SouthExit("jungle_town");

            case "G4_town":
                if (Known("G_Endgame_Town")) return null;
                if (Known("tribe") && (_townBagRead ? _held.Contains("GreatWhiteOneDrop") : RequirementKnown("GreatWhiteOneDrop")) && !Known("kaimana") && !Known("KaomTotem"))
                    return null;
                if (_origin == "G4_7" && _legs.Contains("viaPortal") && !Known("shrike"))
                    return Portal("остров Шрайк");
                if (DarkMistsPending)
                {
                    if (Known("VerisiumSpikes"))
                        return Portal("Dark Mists") ?? Point(Find("Waypoint"), "journeyWaypoint", "Путевая точка → Journey’s End");
                    if (Known("Verisium")) return Point(Find("Dannig"), "verisium", "Данниг → шипы из веризия");
                    return Portal("Dark Mists");
                }
                if (Tile("KalguurShip_Town_01_ghost") is not { } ship) return null;
                var captain = Known("tribe") ? Find("BoatCaptainFemaleTavakaiDefeated", ship.Center, 138)
                    : Find("LilyRothsCrewBrawnTownCaptain", ship.Center, 138) ?? Find("BoatCaptainFemale", ship.Center, 138);
                var voyage = _step?.Key is "introMakoru" or "mapMakoru" ? "Поговорите с Макору"
                    : _step?.Key == "talkRhodri" ? "Поговорите с Родри"
                    : _step?.Key == "toNgakanu" ? "Поговорите с Родри → Нгакану"
                    : "Поговорите с Макору → " + IslandDestination().Name;
                return Point(captain, "captain", voyage)
                    ?? Mark("KalguurShip_Town_01_ghost", "ship", "К причалу · " + voyage);
            case "G4_2_2":
                if (_held.Contains("Verisium") && !Known("VerisiumSpikes"))
                {
                    foreach (var arenaPortal in entities)
                        if (IsArenaPortal(arenaPortal.Metadata) && arenaPortal.CanTarget != false && arenaPortal.Grid != Vec.Zero &&
                            Vec.DistanceSquared(player, arenaPortal.Grid) <= 184 * 184)
                            return Point(new Anchor(arenaPortal.Id, "ArenaQuestPortal", arenaPortal.Grid),
                                "captainPortal", "Войдите в портал на арене");
                    return null;
                }
                if (Known("JourneyEndAfflictionDemonBoss") || Known("darkMists") || Known("BlindBeastSkillBook")) return null;
                if (!Known("CaptainRothBoss"))
                    foreach (var enemy in entities)
                        if (NameMatches(enemy.Metadata, "CaptainRothBoss") && enemy.HasLife && enemy.IsAlive && enemy.Grid != Vec.Zero)
                            return Point(new Anchor(enemy.Id, "CaptainRothBoss", enemy.Grid), "captainFight", HartlinFight);
                if (Known("CaptainRothBoss") && !Known("Verisium") && !Known("VerisiumSpikes")) return null;
                if (Find("TujenJourneysEndSummon") is { } tujen && Vec.Distance(player, tujen.Grid) < 184 &&
                    Point(tujen, "tujenSummon", "Туджен · Dark Mists", 17) is { } summon) return summon;
                if (Known("CaptainRothBoss")) return null;
                return Mark("BossArena_02", "captainRoom", HartlinFight);
            case "G4_1_1":
                if (!Known("ArenaBeastBoss")) return Mark("GoblinTownArena_01", "kinArena", "Победите Слепого зверя");
                if (Tile("GoblinMinesEntrance_01") is not { } mine) return null;
                return Point(Find("AreaTransition_Animate", mine.Center, 92), "warrens", "Вулканические норы")
                    ?? Mark("GoblinMinesEntrance_01", "warrensDoor", "Вулканические норы");
            case "G4_1_2":
                return Known("GoblinGiantBoss") ? null : Mark("GoblinCaveArena_01", "goblinArena", "Победите Крутога");
            case "G4_4_3":
                return Point(Find("NavaliHallsOfTheDead"), "navaliTrial", "Навали → применить татуировку +2");
            case "G4_10":
                if (!_passed.Contains("benedictus")) return null;
                if (Find("HoodedMentorDigsite") is { } mentorDig)
                    return Point(mentorDig, "excavatedSite", ForgeHint);
                if (Tile("BossArena_Forge_PCR_01")?.ForgeRoom is { } room)
                    return new(new(_area, _area, TravelStage, [], "excavatedSite", "entity", "", ForgeHint),
                        "forge:room", room);
                return Point(Find("PrecursorEntranceDoor"), "excavatedSite", ForgeHint);
            case "G4_4_1":
                return Known("G4_4_3") ? Point(Find("BoatCaptainFemale"), "islandCaptain",
                    "Поговорите с Макору → " + IslandDestination().Name) : null;

            case "G5_2" or "G5_3_1" or "G5_6" when _step == null:
            {
                var stages = Stages[_area];
                var initial = _area switch
                {
                    "G5_3_1" => Known("vial") || Known("cisternWheelCleared") ? "findPlaza" : "nests",
                    "G5_6" => "findThrax",
                    _ => "findCistern"
                };
                return OriathFallback(stages.First(s => s.Key == initial),marks);
            }
            case "G5_4" when RewardObserved("armando") || Known("DwarvenPipeBossSkillBook"):
                return OriathPoint("denReturn","Вернитесь в Подполье",marks);
            case "G5_4" when !RewardObserved("armando") && !Known("armando") && !Known("DwarvenPipeBossSkillBook") && !_legs.Contains("local/bossDown"):
                return Mark("Den_PleasureDaddy_02", "armandoRoom", "Арена Армандо → книга +2");
            case "G5_8_2" when !Known("blight") && !Known("SpiritDraught3") && !_legs.Contains("local/bossDown"):
                return Mark("BlightCore01", "blightCore", "Сердце склепа → босс");
            case "G5_11":
                if (_step?.Key == "searchBusts")
                {
                    // Count pickups from the quest inventory. Opening a display or reaching a checkpoint is not a pickup.
                    bool upperPair = _items.Contains("DominusBust1") && _items.Contains("DominusBust2");
                    bool lowerPair = _items.Contains("DominusBust3") && _items.Contains("DominusBust4");
                    if (EstateStairs(marks) is { } estate)
                    {
                        bool upstairs = OnUpperEstateFloor(player, estate);
                        if (upstairs) _legs.Add("estate/upperVisited");
                        if (upstairs && upperPair && !lowerPair &&
                            OriathPoint("local/downstairs", "Спуститесь по центральной лестнице за бюстами", marks) is { } down)
                            return down;
                        if (!upstairs && !upperPair && (lowerPair || !_legs.Contains("estate/upperVisited")) &&
                            OriathPoint("local/upstairs", "Поднимитесь по центральной лестнице за бюстами", marks) is { } up)
                            return up;
                    }
                    if (!(upperPair && lowerPair))
                        SearchAreas = EstateBustSearch(player, marks);
                    return null;
                }
                // The recording crosses levels via two separate transitions.
                // Use a nearby observed transition at the grand staircase during a floor change.
                if (Tile("GrandStaircase_Lower_01") is { } lower && Tile("GrandStaircase_Upper_01") is { } upper)
                {
                    bool returning = Known("bust1") && Known("bust2") && !Known("bust3") && !Known("bust4");
                    var from = returning ? upper : lower;
                    var to = returning ? lower : upper;
                    var leg = returning ? "local/downstairs" : "local/upstairs";
                    if (Vec.Distance(player, to.Center) < 92) _legs.Add(leg);
                    if ((returning || !(Known("bust1") || Known("bust2") || Known("bust3") || Known("bust4"))) &&
                        Vec.Distance(player, from.Center) < 184 &&
                        Point(Find("AreaTransition_Animate", from.Center, 46), leg, "Лестница к следующей паре бюстов") is { } stairs)
                        return stairs;
                }
                foreach (var cp in _anchors.Values.Where(a => a.Name == "Checkpoint_DominusBusts")
                    .OrderBy(a => Vec.DistanceSquared(a.Grid, player)))
                {
                    if (_anchors.Values.Any(a => a.Name.StartsWith("KeyBustDispenser", StringComparison.Ordinal) &&
                        Vec.Distance(a.Grid, cp.Grid) <= 46)) continue;
                    if (Point(cp, "local/bust/" + cp.Id, "Контрольная точка у бюста", Near) is { } leg) return leg;
                }
                return null;
            case "G5_town":
                // Reward legs have priority in NextGoal, and still require their own evidence.
                if (_origin is "G5_13" or "G5_16")
                    return Portal(_origin == "G5_13" ? "Колыбель Девяти" : "Сквер Спасителя");
                return _origin == "G5_8_2" && Known("G5_8_1") ? Point(Find("Waypoint"), "tombsWaypoint") : null;
            case "G6_town":
                if (Known("G6_6_1"))
                    return _origin == "G6_6_1" && _legs.Contains("viaPortal")
                        ? Portal("владения Зверя") : Point(Find("Waypoint"), "beastWaypoint");
                var mentor = Find("HoodedMentorAct6TownStart");
                if (Point(mentor, "dreamMentor", "Поговорите со Скрытным", 17) is { } introduction)
                    return introduction;
                const string expanseHint = "Войдите в Искажённые просторы";
                if (Tile("G6_Town_Main_01") is not { } town)
                    return Point(Find("AreaTransition_Animate"), "expanse", expanseHint);
                // The gate streams in after the town centre. The recorded town
                // template puts its approach below this landmark.
                var approach = town.Center + new Vec(12.5f, 307.5f);
                return Point(Find("AreaTransition_Animate", approach, 69), "expanse", expanseHint)
                    ?? (_legs.Contains("dreamMentor")
                        ? new Goal(new(_area, "G6_1", TravelStage, [], "expanse", "entity", "AreaTransition_Animate", expanseHint),
                            "expanse:" + town.Key, approach)
                        : null);
            case "G6_6_2" when _passed.Contains("beast"):
                return Point(Find("DoryaniEndgameTransition"), "epilogueDoryani", "Дориани → убежище Зиккурата", 17)
                    ?? Point(Find("AreaTransitionEndgameTown"), "epilogueExit", "Убежище Зиккурата → книга +2");
            default: return null;
        }
    }

    private bool DarkMistsPending => _origin == "G4_2_2" &&
        (Known("CaptainRothBoss") || Known("Verisium") || Known("VerisiumSpikes")) &&
        !Known("JourneyEndAfflictionDemonBoss") && !Known("darkMists") && !Known("BlindBeastSkillBook");
}
