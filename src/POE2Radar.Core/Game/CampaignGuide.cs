using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

/// <summary>Provisional directions. Reaching a waypoint is not proof of quest completion.</summary>
public sealed partial class CampaignGuide
{
    private sealed record Rule(string Area, string Destination, int Stage, string[] Needs,
        string Key, string Selector, string Match, string? Hint = null, string[]? HandIn = null);
    private sealed record Goal(Rule Rule, string Id, Vec Grid, uint EntityId = 0);
    private readonly Dictionary<string, Rule[]> _areas;
    private readonly HashSet<string> _passed = new();
    private readonly HashSet<string> _reached = new();
    private readonly HashSet<string> _visited = new();
    private readonly HashSet<string> _items = new();
    private bool Known(string key) => _passed.Contains(key) || _reached.Contains(key)
        || _visited.Contains(key) || _items.Contains(key) || CoveredByPassive(key);
    private readonly HashSet<string> _tileNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Goal> _choices = new();
    private string _area = "";
    private uint _instance;
    private bool _inArea;
    private Rule[] _rules = [];
    private Goal? _current;
    private Goal? _nearby;
    private Rule? _pendingTransition;
    private readonly string? _progressDirectory;
    private string _character = "", _league = "";
    private CampaignProgressFile? _progressFile;
    private volatile bool _suppressed;
    private const float Near = 17; // half diagonal of a 23x23 tile, in grid cells

    public string? ObjectiveKey => InTrial || CampaignFinished ? null : (_current ?? _nearby)?.Rule.Key ?? ActiveStage?.Key;
    public Action<string, Exception>? ProgressError { get; set; }

    // Fixed objects and the last known enemy position within this visit.
    public Vec? StaticTarget(string id) =>
        _inArea && !_suppressed && _current is { } g && g.Id == id && g.Rule.Selector == "entity"
        && (g.Rule.Stage == TravelStage || g.Rule.HandIn != null || g.Rule.Key is "mausoleumExit" or "tombExit" or "navali"
            or "bust1" or "bust2" or "bust3" or "bust4" or "vial" or "tujen" or "finalBook"
            or "waterControl" or "venom" or "letter" or "kaimana" or "mentor")
        ? g.Grid : null;

    // Distance to the centre of a landmark, not an interaction or reward flag.
    private static bool Arrived(Goal g, Vec player)
    {
        float radius = g.Rule.Key switch
        {
            "tree" or "lute" or "tribe" or "navali" or "vial" or "veronica" => 23,
            "mausoleumExit" or "tombExit" or "keth" => 33,
            "siren" or "beast" => 46,
            _ => Near
        };
        return Vec.DistanceSquared(g.Grid, player) <= radius * radius;
    }

    public CampaignGuide(string? progressDirectory = null, long gameSession = 0)
    {
        _progressDirectory = progressDirectory;
        _gameSession = gameSession;
        var asm = typeof(CampaignGuide).Assembly;
        using var stream = asm.GetManifestResourceStream(asm.GetManifestResourceNames()
            .Single(s => s.EndsWith(".campaign.csv", StringComparison.Ordinal)))!;
        using var reader = new StreamReader(stream);
        var rules = new List<Rule>();
        reader.ReadLine();
        while (reader.ReadLine() is { } line)
        {
            // Generated simple table. No commas or quotes in the seven tokens.
            var f = line.Split(',');
            if (f.Length != 7 || line.Contains('"')) throw new InvalidDataException(line);
            rules.Add(new(f[0], f[1], int.Parse(f[2]), f[3].Split(' ', StringSplitOptions.RemoveEmptyEntries),
                f[4], f[5], f[6]));
        }
        using var bonus = new StreamReader(asm.GetManifestResourceStream(asm.GetManifestResourceNames()
            .Single(s => s.EndsWith(".objectives.csv", StringComparison.Ordinal)))!);
        bonus.ReadLine();
        while (bonus.ReadLine() is { } line)
        {
            var f = line.Split(',');
            if (f.Length != 7) throw new InvalidDataException(line);
            var needs = f[3].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            // The first requirement of a town exchange lists equivalent bag items.
            var items = f[4] == "handin" ? needs[0].Split('|') : null;
            if (items != null) needs = needs[1..];
            rules.Add(new(f[0], f[1], 0, needs, f[2], items == null ? f[4] : "entity", f[5], f[6], items));
        }
        _areas = rules.GroupBy(r => r.Area).ToDictionary(g => g.Key, g => g.ToArray());
    }

    internal string Character => _character;
    public bool InTrial { get; private set; }
    public bool IsCampaign => _inArea && CampaignArea(_area);
    private static bool CampaignArea(string area) => area is "G_Endgame_Town" or ['G', >= '1' and <= '6', '_', ..];

    public bool Active => _inArea && (_step != null || _rules.Length > 0 || _travelNames.Length > 0) && (_progressDirectory is null || _character.Length > 0);
    private string? Rescue => _area switch
    {
        "G6_2" => "AsalaDreamRescue", "G6_3" => "DoryaniDreamRescue",
        "G6_4" => "TavakaiDreamRescue", _ => null
    };
    // Final forms observed with positive maximum life in the campaign recordings.
    private (string Name, string Key)? Boss => _area switch
    {
        "G1_5" => ("TheRustKingBoss", "rust"),
        "G1_8" => ("HusbandMonster", "draven"),
        "G1_9" => ("WifeMonster", "asinia"),
        "G1_11" => ("CrowBellBoss_", "crowbell"),
        "G1_12" => ("VoodooKingBoss3", "mists"),
        "G1_15" => ("BaronBossCorruptedWolfForm", "count"),
        "G2_2" => ("Balbala", "balbala"),
        "G2_3" => ("PerennialKingHumanBoss", "tower"),
        "G2_4_1" => ("SerpentClanCasterBoss", "kabala"),
        "G3_3" => ("QuadrillaBoss", "silver"),
        "G4_3_1" => ("GreatWhiteOne", "shark"),
        "G6_5" => ("CountessDreamBoss", "fractured"),
        "G2_10_2" => ("RudjaDreadEngineer", "rudja"),
        "G2_7" => ("TitanBoss", "titanDown"),
        "G2_9_2" => ("GiantSkeletonSnakeBoss_", "torgul"),
        "G2_12" => ("PerennialKing", "jamanra"),
        "G4_3_2" => ("SirenBoss", "siren"),
        "G6_6_2" => ("TheBeastPhase3", "beast"),
        _ => null
    };

    private const string Miller = "SwollenMillerBoss";
    private bool _fighting;
    private bool MatikiIsland => _area is "G4_1_2" or "G4_3_2" or "G4_5_2" or "G4_7";
    public bool UsesEntities => Active && (MatikiIsland || _step != null || CanUseCheckpoints || _area is "G1_1" or "G4_11_2" || _encounter != null || _drops != null || _travelNames.Length > 0 || Rescue != null || Boss != null || _rules.Any(r => r.Selector == "entity"));
    public bool WantsEntity(string metadata)
    {
        if (InTrial) return false;
        if (_area == "G5_1" && NameMatches(metadata, "HarbourGuardBoss")) return true;
        if (_area == "G4_11_2" && TavakaiPhase(metadata) != 0) return true;
        if (_area is "G4_8a" or "G4_8b" && (Ambusher(metadata) || NameMatches(metadata, "TwilightOrderBarrierSegment"))) return true;
        if (IslandComplete && NameMatches(metadata, "BoatCaptainFemale")) return true;
        if (_area == "G4_5_2" && NameMatches(metadata, "PrisonBossDoor")) return true;
        if (CanUseCheckpoints && CheckpointKind(metadata, out _)) return true;
        if (_area == "G2_town" && RecoverLetter && IsTownWaypoint(metadata)) return true;
        if (_area == "G1_1") return NameMatches(metadata, Miller);
        if (_area == "G1_4" && IsTreeStake(metadata)) return true;
        if (WantsStage(metadata) || WantsEncounter(metadata)) return true;
        if (metadata == WorldItem) return _drops != null || _area == "G1_7";
        // A dropped signet proves the kill even on the speed route that skips picking it up.
        if (IsCampaignItem(metadata)) return _drops?.ContainsKey(Path.GetFileName(metadata)) == true ||
            _area == "G1_7" && NameMatches(metadata, "RingOfTheCount");
        foreach (var rule in _rules)
            if (rule.Selector == "entity" && MetadataMatches(rule, metadata)) return true;
        foreach (var name in _travelNames)
            if (NameMatches(metadata, name)) return true;
        return _area == Freythorn && (NameMatches(metadata, RitualAltar) || NameMatches(metadata, BossAltar)
                   || NameMatches(metadata, "VoodooKingBoss2"))
            || Rescue is { } rescue && NameMatches(metadata, rescue)
            || Boss is { } boss && NameMatches(metadata, boss.Name);
    }

    public void Suppress() => _suppressed = true;
    public bool WantsTile(string path) => _tileNames.Contains(Path.GetFileNameWithoutExtension(path)) ||
        _area is "G5_2" or "G5_3_1" or "G5_5" or "G5_6" && OriathFeature(_area, Path.GetFileNameWithoutExtension(path)) != null;

    // Called with the live character identity before entering/advancing a zone.
    public bool SelectCharacter(string character, string league)
    {
        if (string.IsNullOrEmpty(character) || string.IsNullOrEmpty(league))
        {
            Enter("", 0);
            return false;
        }
        if (_character == character && _league == league) return true;
        SaveProgress();
        _departure = null;
        _character = character;
        _townBagRead = false;
        _step = null;
        _druidArena = null;
        _league = league;
        _passed.Clear();
        _reached.Clear();
        _visited.Clear();
        _items.Clear();
        _checkpointVisits.Clear();
        _survey = null;
        _waypoints.Clear();
        _townWaypointSeconds.Clear();
        _interrupted = null;
        _localWaypoint = null;
        _returnPath = [];
        _freythornAltars.Clear();
        _freythornCompleted.Clear();
        _freythornInstance = 0;
        _origin = "";
        _legs.Clear();
        _anchors.Clear();
        _travelNames = [];
        _held.Clear();
        ResetRewardEvidence();
        ObjectiveText = null;
        _nearby = null;
        _area = "";
        _instance = 0;
        _inArea = false;
        _rules = [];
        _current = null;
        _pendingTransition = null;
        _choices.Clear();
        _tileNames.Clear();
        _suppressed = false;
        _progressFile = _progressDirectory is null ? null : new(_progressDirectory, character, league);
        try
        {
            if (_progressFile?.Load() is { } saved)
            {
                _passed.UnionWith(saved.Passed);
                if (saved.Reached is null)
                {
                    if (saved.Area is "G3_3" or "G3_2_1" or "G3_6_1" or "G3_6_2" or "G3_town")
                        _passed.ExceptWith(["core", "sanctum"]);
                    if (saved.Area is "G1_7" or "G1_8" or "G1_9" or "G1_town" && !_passed.Contains("gate"))
                        _passed.ExceptWith(["mausoleum", "tomb", "draven", "asinia"]);
                    // Legacy saves inferred rescues from a selected exit. Recheck ambiguous dreams.
                    if (saved.Area is not ("G6_5" or "G6_6_1" or "G6_6_2" or "G_Endgame_Town"))
                        _passed.ExceptWith(["asala", "tavakai", "thaumaturge", "cocoon1", "cocoon2", "cocoon3"]);
                }
                _reached.UnionWith(saved.Reached ?? []);
                // Older saves recorded the island NPC and arena on approach alone.
                _reached.ExceptWith(["kaimana", "tribe"]);
                // Earlier versions retired this moving boss merely by getting close.
                _reached.Remove("darkMists");
                // dev.16 marked Crowbell complete by walking through his final arena.
                _reached.Remove("crowbell");
                // Older guides marked the arena tile as a completed boss.
                _reached.Remove("mists");
                // Older versions treated arriving at the workshop as picking up the tools.
                _reached.Remove("tools");
                // dev.35 counted proximity to the unrelated Forgotten Corpses arena.
                _reached.Remove("letter");
                // Earlier builds could retire a living Silverfist or Servi on approach.
                _reached.ExceptWith(["silver", "servi"]);
                _survey = saved.CoreSurvey;
                _interrupted = saved.Interrupted;
                _waypoints.UnionWith(saved.Waypoints ?? []);
                // Migrate only contact with a real waypoint, never a mere area visit.
                if (saved.Checkpoints is { } prior)
                    foreach (var visit in prior.Visits)
                        if (visit.Points.Any(p => p.IsWaypoint)) _waypoints.Add(visit.Area);
                if (saved.Checkpoints is { } checkpoints && checkpoints.GameSession == _gameSession)
                    foreach (var visit in checkpoints.Visits) _checkpointVisits[visit.Area] = visit;
                if (saved.Freythorn is { } ritual && ritual.GameSession == _gameSession)
                {
                    _freythornInstance = ritual.Instance;
                    _freythornCompleted.UnionWith(ritual.Completed);
                }
                _visited.UnionWith(saved.Visited ?? []);
                // Previous builds retired these local goals on approach alone.
                _reached.ExceptWith(["torgul", "jamanra", "ruby", "fractured"]);
                // Old saves counted the tree tile as a completed interaction.
                if (_reached.Remove("tree") && _visited.Contains("G1_7")) _passed.Add("tree");
                _items.UnionWith(saved.Items ?? []);
                RestoreBossProgress();
                _area = saved.Area;
                _instance = saved.Instance;
                _origin = saved.Origin ?? "";
                _legs.UnionWith(saved.Legs ?? []);
                // dev.28 could record the first crypt conversation as the final one.
                if (_area == "G5_8_2" && _legs.Remove(StagePrefix + "afterSkull"))
                {
                    if (_items.Contains("SpiritDraught3")) _legs.Add(StagePrefix + "cryptReturn");
                    else _passed.Remove("blight");
                }
                _rules = _areas.GetValueOrDefault(_area) ?? [];
                if (saved.Reached != null || _area != "G6_1")
                    _pendingTransition = _rules.FirstOrDefault(r => r.Key == saved.Pending);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ProgressError?.Invoke("load", ex);
            Console.Error.WriteLine($"Campaign progress load failed: {ex.Message}");
        }
        return true;
    }

    private void SaveProgress()
    {
        if (_progressFile is null) return;
        try
        {
            _progressFile.Save(new CampaignProgress
            {
                Character = _character, League = _league, Area = _area,
                Pending = (_current?.Rule ?? _pendingTransition)?.Key,
                Instance = _instance, Origin = _origin, Legs = _legs.Order(StringComparer.Ordinal).ToArray(),
                Passed = _passed.Order(StringComparer.Ordinal).ToArray(),
                Reached = _reached.Order(StringComparer.Ordinal).ToArray(),
                Visited = _visited.Order(StringComparer.Ordinal).ToArray(),
                Items = _items.Order(StringComparer.Ordinal).ToArray(),
                Waypoints = _waypoints.Order(StringComparer.Ordinal).ToArray(),
                Interrupted = _interrupted,
                CoreSurvey = _survey,
                Checkpoints = _checkpointVisits.Count == 0 ? null : new(_gameSession,
                    _checkpointVisits.Values.OrderBy(v => v.Area, StringComparer.Ordinal).ToArray()),
                Freythorn = _freythornCompleted.Count == 0 ? null : new(_gameSession, _freythornInstance,
                    _freythornCompleted.Order().ToArray())
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ProgressError?.Invoke("save", ex);
            Console.Error.WriteLine($"Campaign progress save failed: {ex.Message}");
        }
    }

    // Explicit objective observations can override the provisional traversal history.
    public void SetProgress(string key, bool passed)
    {
        if (passed) _passed.Add(key);
        else { _passed.Remove(key); _reached.Remove(key); }
        _current = null;
        _pendingTransition = null;
        SaveProgress();
    }

    public void Enter(string area, uint instance)
    {
        // Remember the unlocked destination, not a completed trial. Keep the
        // campaign area, its origin and its quest step across rooms and relogs.
        string? trial = area switch
        {
            "G2_13" => "G2_13",
            "G3_10" => "G3_10",
            // Keep the return line on a lobby relog. Later visits to run
            // the trial are silent, including the trip back from a trial room.
            "G3_10_Airlock" when ChaosOpened && (_area != area || Known("G3_10")) => area,
            _ when area?.StartsWith("Sanctum_", StringComparison.Ordinal) == true => "G2_13",
            _ => null
        };
        InTrial = trial != null;
        if (trial != null)
        {
            _inArea = false;
            ObjectiveText = null;
            _tileNames.Clear();
            if (_visited.Add(trial)) SaveProgress();
            return;
        }
        // A loading/login snapshot hides the line but preserves the previous leg until
        // the next real area establishes whether its intended transition was traversed.
        if (string.IsNullOrEmpty(area)) { _inArea = false; _tileNames.Clear(); return; }
        if (_inArea && _area == area && _instance == instance) return;
        var previous = _current?.Rule ?? _pendingTransition;
        TrackInterruption(area, previous);
        if (_area == area) _current = null;
        else _druidArena = null;
        // An ordinary exit is reusable. Choosing a transition never proves a rescue.
        // Old saves may still contain permanent flags for these one-way directions.
        _areas.TryGetValue(area, out var returning);
        if (returning != null)
            foreach (var r in returning)
                if (r.Hint == null && r.Destination != area && !returning.Any(next => next.Needs.Contains(r.Key))
                    && r.Key is not ("mausoleum" or "tomb" or "cocoon1" or "cocoon2" or "cocoon3" or "sanctum"))
                    _passed.Remove(r.Key);

        if (CampaignArea(area)) _visited.Add(area);
        if (area == "G1_town" && Known("rust")) _passed.Add("spikes");
        if (area == "G1_7")
        {
            if (Known("mausoleumExit")) _passed.Add("draven");
            if (Known("tombExit")) _passed.Add("asinia");
        }
        // A re-entry into the same tomb has not taken us back to the cemetery.
        if (area == "G1_8" && !Known("draven")) _reached.Remove("mausoleumExit");
        if (area == "G1_9" && !Known("asinia")) _reached.Remove("tombExit");
        if (area == "G1_8" && !Known("mausoleumExit")) _reached.Remove("mausoleum");
        if (area == "G1_9" && !Known("tombExit")) _reached.Remove("tomb");
        if (area == "G3_2_1") _passed.Add("barrens");
        if (area == "G3_6_2" && !Known("sanctum")) _reached.Remove("core");
        if (area == "G3_2_2" || Known("VaalSoulGem") || _passed.Contains("core"))
            _passed.UnionWith(["barrens", "sanctum"]);
        if (area == "G6_1")
        {
            if (Known("cocoon1")) _passed.Add("asala");
            if (Known("cocoon2")) _passed.Add("thaumaturge");
            if (Known("cocoon3")) _passed.Add("tavakai");
        }
        if (area is "G6_5" or "G6_6_1" or "G6_6_2" or "G_Endgame_Town")
            _passed.UnionWith(["asala", "thaumaturge", "tavakai"]);
        _held.Clear();
        _coreDrops.Clear();
        _coreBagRead = false;
        _coreChange = 0;
        _wings = null;
        _workshopRooms = null;
        SearchAreas = [];
        _townBagRead = false;
        ResetRewardEvidence();
        _nearby = null;
        if (area != _area)
        {
            _origin = _area;
            bool atTower = _legs.Contains("atTower");
            bool atChurch = _passed.Contains("followPreacher");
            bool arenaTransfer = area == "G5_town" && _origin == "G5_6" && _legs.Contains(ArenaTownTransfer);
            var townJourney = Field(_origin) && area.EndsWith("_town", StringComparison.Ordinal) && _origin[1] == area[1]
                ? PendingTownJourney() : null;
            var caravanStep = area == "G2_town" && _origin is "G2_10_2" or "G2_3a"
                ? RisuCaravanSteps.FirstOrDefault(s => _legs.Contains(StagePrefix + s.Key)) : null;
            // Only the storm story step carries a Zarka conversation into town.
            // Ascent to Power never selects an NPC or a caravan destination.
            if (area == "G2_town" && _origin == "G2_3" && _legs.Contains(StagePrefix + "stormReturn"))
                caravanStep = Stages[area].Single(s => s.Key == "stormZarka");
            _legs.Clear();
            if (arenaTransfer) _legs.Add(ArenaTownTransfer);
            if (townJourney != null) _legs.Add(TownJourneyPrefix + townJourney);
            if (caravanStep != null) RememberStage(caravanStep);
            if (_origin == "G2_3" && atTower) _legs.Add("returnGate");
            if (_origin == "G4_8a" && atChurch) _legs.Add("leftChurch");
        }
        else if (_instance != instance)
        {
            // The arrival portal and local observations belong to the original instance.
            _legs.RemoveWhere(key => key is "viaPortal" or "arrived" or "returning"
                || key.StartsWith("local/", StringComparison.Ordinal));
        }
        _anchors.Clear();
        _departure = null;
        _area = area;
        _instance = instance;
        EnterCoreMap();
        _inArea = true;
        _fighting = false;
        _crowbellPosition = null;
        _transitionTerrain = null;
        _transitionMarks = null;
        _dreadTerrain = null;
        _dreadFloor = null;
        _venomFloor = null;
        _venomTerrain = null;
        _floorTerrain = null;
        _floorMarks = null;
        _navaliRoom = null;
        _trialMarks = null;
        _trialDoors = [];
        _connectedFloor = null;
        _floorExit = null;
        _transitionFootprints = [];
        _transitionEvidence = null;
        if (area == Freythorn && _freythornInstance != instance)
        {
            _freythornInstance = instance;
            _freythornAltars.Clear();
            _freythornCompleted.Clear();
        }
        // A retry after death can start outside a previously reached arena.
        // Older versions wrote this key simply for walking into the forge tile.
        if (area == "G4_10") _reached.Remove("benedictus");
        if (area is "G4_3_2" or "G2_10_2" && Boss is { } retry)
            _reached.Remove(retry.Key);
        _rules = returning ?? [];
        _suppressed = false;
        _current = null;
        _pendingTransition = previous?.Area == area && !_passed.Contains(previous.Key) ? previous : null;
        _tileNames.Clear();
        _drops = Drops.GetValueOrDefault(area);
        _encounter = Encounters.GetValueOrDefault(area);
        ConfigureTravel();
        if (area == "G2_12") _tileNames.Add("DreadnoughtArena_03");
        ResumeInterruption();
        RestoreStage();
        foreach (var r in _rules)
            if (r.Selector == "tile") _tileNames.Add(r.Match);
        SaveProgress();
    }

    private static bool TileMatches(Rule rule, Poe2Live.Landmark mark) => rule.Selector switch
    {
        "tile" => string.Equals(Path.GetFileNameWithoutExtension(mark.Path), rule.Match, StringComparison.OrdinalIgnoreCase),
        "label" => string.Equals(mark.CuratedName, rule.Match, StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    public string? Next(Vec player, IReadOnlyList<Poe2Live.Landmark> marks,
                        IReadOnlyList<Poe2Live.EntityDot> entities) => Next(player, marks, entities, null);

    public string? Next(Vec player, IReadOnlyList<Poe2Live.Landmark> marks,
                        IReadOnlyList<Poe2Live.EntityDot> entities, Poe2Live.TerrainData? terrain)
    {
        ObjectiveText = null;
        SearchAreas = [];
        CoreActivated = false;
        WaterwayPlateReached = false;
        if (CampaignFinished)
        {
            _current = _nearby = null;
            _pendingTransition = null;
            _interrupted = null;
            return null;
        }
        if (!IsCampaign || _suppressed || player == Vec.Zero || (_progressDirectory != null && _character.Length == 0))
            return null;
        if (_area == Freythorn)
        {
            ObserveTravel(player, entities);
            _current = FreythornGoal(player, marks, entities);
            _pendingTransition = null;
            _nearby = null;
            ObjectiveText = FreythornSearchHint ?? Describe(_current?.Rule);
            SaveProgress();
            return _current?.Id;
        }
        if (TreePending)
        {
            _current = TreeGoal(player, marks, entities);
            _pendingTransition = null;
            _nearby = null;
            ObjectiveText = TreeHint;
            SaveProgress();
            return _current?.Id;
        }
        if (_area == "G1_1")
        {
            var miller = MillerGoal(marks, entities);
            if (!MillerCleared)
            {
                _current = miller;
                _nearby = null;
                _pendingTransition = null;
                ObjectiveText = MillerHint;
                SaveProgress();
                return miller?.Id;
            }
        }
        // A missing entity snapshot during combat cannot unlock a cemetery exit.
        if (_area == "G2_12" && !Known("jamanra"))
        {
            _current = DreadnoughtGoal(player, marks, entities, terrain);
            _pendingTransition = null;
            _nearby = null;
            ObjectiveText = _current?.Rule.Hint ?? (Known("jamanra") ? Describe(null) : "Победите Джаманру");
            SaveProgress();
            return _current?.Id;
        }
        if (_area == "G4_11_2" && !_passed.Contains("tribe") &&
            TavakaiGoal(player, marks, entities, terrain) is { } tavakai)
        {
            _current = tavakai;
            _nearby = null;
            _pendingTransition = null;
            ObjectiveText = tavakai.Rule.Hint;
            SaveProgress();
            return tavakai.Id;
        }
        if (Boss is { } boss && !_passed.Contains(boss.Key) && !CoveredByPassive(boss.Key))
            foreach (var e in entities)
            {
                if (!e.HasLife || !NameMatches(e.Metadata, boss.Name)) continue;
                _fighting = e.IsAlive;
                if (!_fighting && !(_area == "G6_5" && _step?.Key is "fightOriana" or "listenOriana"))
                {
                    _passed.Add(boss.Key);
                    if (boss.Key == "draven") _reached.Add("mausoleum");
                    if (boss.Key == "asinia") _reached.Add("tomb");
                }
                break;
            }
        if (_area == "G1_11" && _current?.Rule.Key == "freythorn" && !Known("crowbell") && !RewardObserved("crowbell"))
        {
            var start = _rules.Single(r => r.Key == "crowbell");
            foreach (var m in marks)
                if (TileMatches(start, m) && Vec.DistanceSquared(player, m.Center) <= 46 * 46)
                {
                    _current = new Goal(start, "t:" + m.Key, m.Center);
                    break;
                }
        }
        if (_area == "G2_6")
        {
            // Large seal rooms can be crossed in any order, including on the way to the relic altar.
            foreach (var mark in marks)
                if (Vec.DistanceSquared(mark.Center, player) <= 69 * 69)
                    foreach (var rule in _rules)
                        if (rule.Key is "seal1" or "seal2" or "seal3" && TileMatches(rule, mark))
                            _reached.Add(rule.Key);
        }
        ObserveLocalWaypoint(player, entities);
        ObserveTravel(player, entities);
        ObserveCores(player, entities, marks);
        if (_area == "G4_4_1" && !RewardObserved("navali") &&
            NavaliGift(player, marks, entities, terrain) is { } gift)
        {
            _current = gift;
            _nearby = null;
            _pendingTransition = null;
            ObjectiveText = gift.Rule.Hint;
            SaveProgress();
            return gift.Id;
        }
        if (MatikiIsland)
            foreach (var cage in entities)
                if (cage.CanTarget == true && !cage.Opened && cage.Grid != Vec.Zero && NameMatches(cage.Metadata, "KaruiElderCage"))
                {
                    _current = Signal(cage, "freeMatiki", "Освободите Матики");
                    _nearby = null;
                    _pendingTransition = null;
                    ObjectiveText = _current.Rule.Hint;
                    SaveProgress();
                    return _current.Id;
                }
        if (_area == "G3_town" && !Known("drain") && (UniqueTile(marks, "jungle_town_waterlowered") != null ||
            _origin == "G3_2_2" && _anchors.Values.Any(a => a.Name == "LowerDoorTransition") &&
            UniqueTile(marks, "jungle_town") == null))
            _passed.Add("drain");
        if (IslandComplete)
            foreach (var npc in entities)
                if (NameMatches(npc.Metadata, "BoatCaptainFemale") && npc.Grid != Vec.Zero && Vec.Distance(player, npc.Grid) < 184)
                {
                    _current = Signal(npc, "islandCaptain", "Поговорите с Макору → " + IslandDestination().Name);
                    _nearby = null;
                    _pendingTransition = null;
                    ObjectiveText = _current.Rule.Hint;
                    SaveProgress();
                    return _current.Id;
                }
        if (_area == "G4_4_3" && (IslandComplete || _held.Contains("Tattoo4")))
        {
            _current = _nearby = null;
            _pendingTransition = null;
            ObjectiveText = IslandComplete ? "Вернитесь на корабль" : "Примените татуировку +2";
            SaveProgress();
            return null;
        }
        if (_area == "G2_town" && _held.Contains("FinalLetterSkillBook") ||
            _area == "G_Endgame_Town" && _held.Contains("BeastKilledSkillBook"))
        {
            _current = _nearby = null;
            _pendingTransition = null;
            ObjectiveText = "Использовать книгу +2";
            return null;
        }
        if (TownJourneyDestination() is { } transit)
        {
            _current = TownJourneyWaypoint(transit);
            _pendingTransition = null;
            _nearby = null;
            ObjectiveText = _current?.Rule.Hint ?? "Путевая точка → " + ArenaOnwardName(transit);
            SaveProgress();
            return _current?.Id;
        }
        if (TownHandIn(player, entities) is { } exchange)
        {
            _current = exchange;
            _nearby = null;
            ObjectiveText = Describe(exchange.Rule);
            SaveProgress();
            return exchange.Id;
        }
        if ((_area == "G2_town" && _townBagRead && RecoverLetter) || ReturnLetterFromDeshar)
        {
            var returning = ReturnLetterFromDeshar;
            _current = returning ? null : TownJourneyWaypoint("G2_8", "Дешар · письмо для Шамбрин");
            _pendingTransition = null;
            _nearby = null;
            ObjectiveText = returning ? "Вернитесь в караван · отдайте письмо Шамбрин" :
                _current?.Rule.Hint ?? "Дешар · найдите прощальное письмо";
            return _current?.Id;
        }
        if (_area == "G5_town" && _step?.Key == "slums" && _origin == "G5_2" &&
            _legs.Contains("viaPortal") && Travel(player, marks, entities) is { Rule.Key: "returnPortal" } returnToSlums)
        {
            _current = returnToSlums;
            _pendingTransition = null;
            _nearby = null;
            ObjectiveText = Describe(returnToSlums.Rule);
            SaveProgress();
            return returnToSlums.Id;
        }
        if (_area == "G5_1") ObserveOdyg(entities);
        if (_area.StartsWith("G5_", StringComparison.Ordinal)) ObserveOriathFight(entities);
        if (ActiveStage is { } stage && stage.Key != "generators")
        {
            _current = stage.Key == "returnVeronica" ? ArenaOnwardGoal(player,marks,entities,terrain)
                : StageGoal(stage, player, marks, entities, terrain);
            _pendingTransition = null;
            _nearby = null;
            ObjectiveText = stage.Key is "freeRisu" or "grandArena" or "returnVeronica"
                or "cradleArena" or "ceremony" or "reachSarcophagus" or "essie" or "talkRescue" or "locateNexusBeast" or "fightBeast"
                ? _current?.Rule.Hint ?? stage.Hint : stage.Hint;
            if (stage.Key == "returnVeronica" && _legs.Contains(ArenaTownTransfer) && ArenaOnwardWaypoint() is { } onward)
                ObjectiveText = ArenaPortalHint(onward);
            SaveProgress();
            return _current?.Id;
        }
        // A checkpoint reload can change InstanceSequence before the druid respawns.
        // Carry only the arena identity, never a previous entity ID or position.
        if (_area == "G1_6" && _druidArena != null && !_legs.Contains(Fighting) && marks.Count != 0)
        {
            if (UniqueTile(marks, "BossArena_01") is { } arena && arena.Key == _druidArena &&
                Vec.DistanceSquared(player, arena.Center) <= 184 * 184)
                BeginFight();
            _druidArena = null;
        }
        if (FightingGoal(player, entities, out var combat))
        {
            if (_area == "G1_6") _druidArena ??= UniqueTile(marks, "BossArena_01")?.Key;
            _current = combat;
            _nearby = null;
            _pendingTransition = null;
            ObjectiveText = combat?.Rule.Hint ?? _encounter!.Hint;
            SaveProgress();
            return combat?.Id;
        }
        if (_area == "G6_4" && _step?.Key == "findDreamer" && !_legs.Contains(Defeated) &&
            terrain != null && TavakaiDreamApproach(player, marks, terrain) is { } deck)
        {
            _current = deck;
            _nearby = null;
            _pendingTransition = null;
            ObjectiveText = deck.Rule.Hint;
            SaveProgress();
            return deck.Id;
        }
        if (_area is "G4_8a" or "G4_8b" && ChurchGoal(player, entities, out var church, out var churchHint))
        {
            _current = church;
            _nearby = null;
            _pendingTransition = null;
            ObjectiveText = churchHint;
            SaveProgress();
            return church?.Id;
        }
        if (Rescue is { } rescue && entities.Any(e => NameMatches(e.Metadata, rescue)
                && Vec.DistanceSquared(e.Grid, player) <= Near * Near))
        {
            _passed.Add(_rules.Single(r => r.Destination == "G6_1").Key);
            _reached.Add(_rules.Single(r => r.Destination == _area).Key);
            _current = null;
        }
        if (_current?.Rule.Stage == TravelStage && _area != "G4_4_2") _current = null;
        var visibleGoal = VisibleGoal(player, entities, marks);
        if (_area == "G4_4_2")
        {
            visibleGoal = TotemGoal(player, marks, visibleGoal);
            if (_current?.Rule.Stage == TravelStage) _current = null;
        }
        if ((visibleGoal ?? LocalGoal(player, marks)) is { } signal)
        {
            if (signal.Rule.Key == "venomExit" && terrain != null)
                signal = VenomApproach(signal, player, terrain);
            _current = signal;
            _nearby = null;
            _pendingTransition = null;
            ObjectiveText = Describe(signal.Rule);
            SaveProgress();
            return signal.Id;
        }
        if (_area == "G6_6_2" && !Known("beast") && terrain != null && NexusApproach(player, marks, entities, terrain) is { } nexus)
        {
            _current = nexus;
            _nearby = null;
            _pendingTransition = null;
            ObjectiveText = nexus.Rule.Hint;
            SaveProgress();
            return nexus.Id;
        }
        // The ground item may appear after the death frame. Keep the pickup
        // reminder until the bag confirms it, without inventing a position.
        if (_area == "G2_2" && _passed.Contains("balbala") && !Known("SanctumKeyQuest") && !Known("G2_13") ||
            _area == "G3_5" && _legs.Contains(Defeated) && !Known("UltimatumKeyQuest"))
        {
            _current = _nearby = null;
            _pendingTransition = null;
            ObjectiveText = _area == "G2_2" ? "Заберите барью Балбалы" : "Заберите ультиматум Химеры";
            SaveProgress();
            return null;
        }
        if (_area == "G3_10_Airlock" || _area == "G3_5" && (!ChaosOpened || !Known("UltimatumKeyQuest")))
        {
            _current = ChaosGoal(player, marks, combat);
            _pendingTransition = null;
            _nearby = null;
            ObjectiveText = _current?.Rule.Hint ?? ChaosHint;
            SaveProgress();
            return _current?.Id;
        }
        if (!CoreWaypoint && WaypointReturn(player, marks) is { } jump)
        {
            _current = jump;
            _nearby = null;
            ObjectiveText = Describe(jump.Rule);
            SaveProgress();
            return jump.Id;
        }
        // A missing rescue anchor must not bring back the finished arena route.
        if (WaypointDetour || AfterExecutioner || AfterRath)
        {
            _current = Travel(player, marks, entities);
            _pendingTransition = null;
            _nearby = null;
            ObjectiveText = Describe(_current?.Rule);
            SaveProgress();
            return _current?.Id;
        }
        if (_area == "G3_6_1" && !Known("sanctum") || _area == "G3_6_2" && !Known("VaalSoulGem") && !_passed.Contains("core"))
        {
            _current = _area == "G3_6_1" ? MachineGoal(player, marks, out var hint) :
                SanctumGoal(player, marks, terrain, out hint);
            RetireEmptyRooms(player, entities, terrain);
            _pendingTransition = null;
            _nearby = null;
            ObjectiveText = _current != null ? Describe(_current.Rule) : hint;
            SaveProgress();
            return _current?.Id;
        }
        if (_area == "G3_12" && !_passed.Contains("kopec") &&
            (terrain != null || marks.Any(m => m.CuratedName == "Stairs Up")))
        {
            _current = FloorGoal(player, marks, entities, terrain);
            _pendingTransition = null;
            _nearby = null;
            ObjectiveText = Describe(_current?.Rule);
            SaveProgress();
            return _current?.Id;
        }
        // The surface and the spiral share an area ID but have no walkable link.
        // Once inside, the surface tile is unreachable even if its transition is cached.
        if ((_area == "G4_4_1" && !Known("G4_4_2") ||
             _area == "G4_4_2" && Known("BlankTattoo4") && !Known("G4_4_3")) &&
            FloorGoal(player, marks, entities, terrain) is { } passage)
        {
            _current = passage;
            _pendingTransition = null;
            _nearby = null;
            ObjectiveText = passage.Rule.Hint;
            SaveProgress();
            return passage.Id;
        }
        if (_area == "G5_13" && combat == null && CradleApproach(player,marks) is { } cradle)
        {
            _current = cradle;
            _nearby = null;
            _pendingTransition = null;
            ObjectiveText = cradle.Rule.Hint;
            SaveProgress();
            return cradle.Id;
        }
        var result = NextGoal(player, marks, entities);
        string? unresolvedGate = null;
        if (_area == "G1_15" && !_passed.Contains("count") && (_current == null || _current.Rule.Key == "count"))
        {
            _current = FloorGoal(player, marks, entities, terrain);
            result = _current?.Id;
            if (_current == null && _nearby == null)
                unresolvedGate = "Найдите лестницу или лифт к Геонору";
        }
        else if (_current is { } exit && TryResolveRecordedTransition(exit.Rule, marks, terrain, out var gate, out unresolvedGate))
        {
            _current = gate;
            result = gate?.Id;
        }
        else if (_current is { } landmark && DestinationTile(landmark.Rule.Key) && TileExit(landmark, marks) is { } observed)
        {
            _current = observed;
            result = observed.Id;
        }
        else if (_current?.Rule.Key is "huntingExit" or "freythorn" or "farm" or "templar" or "den" or "cradle" or "square" or "excavation" &&
            RefineExit(player, _current) is { } precise)
        {
            _current = precise;
            result = precise.Id;
        }
        if (_nearby != null && (!Arrived(_nearby, player) ||
            !_nearby.Rule.Needs.All(Eligible))) _nearby = null;
        if (result == null && _nearby == null && _travelNames.Length != 0)
        {
            _current = Travel(player, marks, entities);
            result = _current?.Id;
        }
        if (combat != null && LeadsPastFight(_current?.Rule.Key))
        {
            BeginFight();
            _current = combat;
            _nearby = null;
            _pendingTransition = null;
            result = combat.Id;
        }
        else if (_current is { Rule.Key: "square", Rule.Selector: "tile" } lookout)
        {
            var down = _legs.Contains(Defeated);
            _current = lookout with { Rule = lookout.Rule with
            {
                Stage = TravelStage, Key = down ? "seaGate" : "magnusApproach",
                Hint = down ? "Откройте морские ворота рычагом → площадь" : "Найдите Магнуса у морских ворот"
            }};
        }
        if (_area.StartsWith("G5_", StringComparison.Ordinal) && _current is { Rule.Selector: "tile" } selected &&
            OriathPoint(selected.Rule.Key, selected.Rule.Hint, marks) is { } adjusted)
        {
            _current = adjusted;
            result = adjusted.Id;
        }
        ObjectiveText = unresolvedGate ?? Describe(_nearby?.Rule ?? _current?.Rule);
        SaveProgress();
        return result;
    }

    private string? NextGoal(Vec player, IReadOnlyList<Poe2Live.Landmark> marks,
                             IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        if (_rules.Length == 0) return null;
        var estateStairs = _area == "G5_11" && _step?.Key == "searchBusts" ? EstateStairs(marks) : null;
        bool BustOnOtherFloor(Rule rule, Vec target) =>
            estateStairs is { } stairs && rule.Key is "bust1" or "bust2" or "bust3" or "bust4" &&
            OnUpperEstateFloor(player, stairs) != OnUpperEstateFloor(target, stairs);
        // Keep the altar location while the inventory is catching up. Walking away
        // still allows the onward exit without a confirmed sacrifice.
        if (_current is { Rule.Key: "dagger" } dagger && Known("SacrificialHeart") &&
            !Known("AggoratDagger") && (Arrived(dagger, player) ||
                (_reached.Contains("dagger") && Vec.Distance(player, dagger.Grid) <= 46)))
        {
            _reached.Add("dagger");
            return dagger.Id;
        }
        if (_area == "G1_5") return null; // Multiple checkpoints, only the boss confirms completion.
        if (_area == "G6_1")
        {
            // Honour an approach to a different unfinished dream. Do not mark a rescue.
            var approach = ApproachedDream(player, marks);
            if (approach != null)
            {
                _current = approach;
                _pendingTransition = null;
                return approach.Id;
            }
        }
        // A player approaching the actual farm gate can bypass Freythorn without
        // permanently retiring its spirit reward. A dead-end tile alone is ambiguous.
        if (_area == "G1_11" && !Known("mists"))
        {
            var farm = _rules.Single(r => r.Key == "farm");
            foreach (var m in marks)
                if (TileMatches(farm, m) && Vec.Distance(player, m.Center) <= 6 * 23 &&
                    RefineExit(player, new(farm, "t:" + m.Key, m.Center)) is { } gate &&
                    Vec.Distance(player, gate.Grid) <= 33)
                {
                    _current = gate;
                    _pendingTransition = null;
                    return gate.Id;
                }
        }
        // Follow a nearby onward exit if the player bypassed a detour or missed the boss
        // samples. Do not advance the missing prerequisite in the save.
        var exitKey = _area switch
        {
            "G3_16" => "chambers", "G5_7" => "hallowed", "G5_10" => "templar", "G5_15" => "square",
            _ => null
        };
        if (exitKey != null)
        {
            var exit = _rules.Single(r => r.Key == exitKey);
            // Select in the vicinity of the exit and keep it through small position changes.
            var radius = _current?.Rule == exit || _pendingTransition == exit ? 8 * 23 : 6 * 23;
            foreach (var m in marks)
                if (TileMatches(exit, m) && (Vec.DistanceSquared(player, m.Center) <= radius * radius ||
                    OnwardEvidence(player, m, marks)))
                {
                    if (_current?.Rule != exit || _current.Grid != m.Center)
                        _current = new(exit, "t:" + m.Key, m.Center);
                    _pendingTransition = null;
                    return _current.Id;
                }
            if (_current?.Rule == exit && _rules.Any(r => r.Hint != null && !Done(r)
                    && r.Needs.All(Eligible) && marks.Any(m => TileMatches(r, m))))
                _current = null;
        }
        // A live search instruction outranks the exit, even if it arrives after
        // the first frame. The corpse tile repeats and cannot locate the soldier.
        bool searchingLetter = _area == "G2_8" && FindLetter && (_legs.Contains("searchLetter") || RecoverLetter);
        if (searchingLetter && _current?.Rule.Key == "mourning") _current = null;
        if (_area == "G2_8" && FindLetter)
        {
            var rule = _rules.Single(r => r.Key == "letter");
            // Refresh the corpse from the current entity list before using the cached position.
            var corpse = entities.Where(e => !e.Opened && Matches(rule, e))
                .OrderBy(e => (e.CanTarget != true, !e.Poi, Vec.DistanceSquared(player, e.Grid))).FirstOrDefault();
            if (corpse.Id != 0)
            {
                _current = new(rule, "e:" + corpse.Id, corpse.Grid, corpse.Id);
                _pendingTransition = null;
                return _current.Id;
            }
        }

        // Keep a selected leg stable across ticks unless stronger evidence arrives.
        if (_current is { } selected && (Done(selected.Rule) || !selected.Rule.Needs.All(Eligible) ||
            BustOnOtherFloor(selected.Rule, selected.Grid)))
            _current = null;
        if (_current != null && (_current.Rule.Hint == null || _current.Rule.Key == "halls") && entities.Count != 0 &&
            _rules.Any(r => r.Hint != null && r.Selector == "entity" && !Done(r)
                && r.Needs.All(Eligible) && entities.Any(e => Matches(r, e))))
            _current = null;
        if (_current is { } current)
        {
            if (current.Rule.Selector == "entity")
            {
                bool visible = false;
                foreach (var e in entities)
                {
                    if (e.Id != current.EntityId) continue;
                    if (!Matches(current.Rule, e)) { _current = null; break; }
                    visible = true;
                    if (current.Grid != e.Grid) _current = current = current with { Grid = e.Grid };
                    if (current.Rule.Hint == null && (e.IconComplete || e.Opened)) _passed.Add(current.Rule.Key);
                    break;
                }
                if ((visible || StaticTarget(current.Id) != null) && !Done(current.Rule))
                {
                    if (current.Rule.Hint == null || current.Rule.Key is "darkMists" or "letter" or "silver" or "finalBook" || !Arrived(current, player)) return current.Id;
                    _reached.Add(current.Rule.Key);
                    _nearby = current;
                }
                _current = null;
            }
            else if (current.Rule.Key == "sacrifice" &&
                     (_held.Contains("SacrificialHeart") || _held.Contains("AggoratDagger")) &&
                     marks.Any(m => m.Center == current.Grid && TileMatches(current.Rule, m)))
            {
                // A tile centre is not an inventory signal. Keep the interaction
                // until both items leave, even across repeated inventory polls.
                return current.Id;
            }
            else if (current.Rule.Key is "drain" or "crowbell" or "torgul" or "jamanra" or "fractured" or "ruby" or "arastas" or "benedictus" or "tribe")
            {
                // Reaching the tile does not complete the encounter or operate the lever.
                return current.Id;
            }
            else if ((current.Rule.Area == current.Rule.Destination || current.Rule.Key is "mausoleum" or "tomb") &&
                     current.Rule.Key != "tools" && Arrived(current, player))
            {
                // Local waypoint reached. Quest/reward state remains unknown.
                _reached.Add(current.Rule.Key);
                if (current.Rule.Hint != null) _nearby = current;
                _current = null;
            }
            else
            {
                if (current.Rule.Key == "farm")
                    foreach (var m in marks)
                        if (TileMatches(current.Rule, m) && Vec.Distance(player, m.Center) + 23 < Vec.Distance(player, current.Grid))
                            _current = current = new(current.Rule, "t:" + m.Key, m.Center);
                foreach (var m in marks)
                    if (m.Center == current.Grid && TileMatches(current.Rule, m)) return current.Id;
                _current = null;
            }
        }

        // Resolve completed objects first so the final interaction can expose the next stage on this tick.
        foreach (var r in _rules)
        {
            if (r.Hint != null || r.Selector != "entity" || _passed.Contains(r.Key)) continue;
            foreach (var e in entities)
                if ((e.Opened || e.IconComplete) && Matches(r, e)) { _passed.Add(r.Key); break; }
        }
        _choices.Clear();
        int stage = int.MaxValue;
        foreach (var r in _rules)
        {
            if (searchingLetter && r.Key == "mourning") continue;
            if (r.Key == "totems" || Done(r) || r.Stage > stage || !r.Needs.All(Eligible)) continue;
            // An unobserved bonus must never mask a real story target.
            int before = _choices.Count;
            if (r.Selector == "entity")
            {
                foreach (var e in entities)
                {
                    if (!Matches(r,e) || BustOnOtherFloor(r, e.Grid)) continue;
                    _choices.Add(new(r, "e:" + e.Id, e.Grid, e.Id));
                }
            }
            else
            {
                if (r.Key == "sacrifice" && marks.Any(m => m.CuratedName == "Sacrificial Dagger (+2 Passive)"))
                {
                    foreach (var m in marks)
                        if (m.CuratedName == "Sacrificial Dagger (+2 Passive)")
                            _choices.Add(new(r with { Match = m.CuratedName }, "t:" + m.Key, m.Center));
                }
                else foreach (var m in marks)
                    if (TileMatches(r,m) && !(r.Key == "sacrifice" &&
                        Path.GetFileNameWithoutExtension(m.Path) == "Aggorat_AtziriAltar_01")) _choices.Add(new(r, "t:" + m.Key, m.Center));
            }
            if (_choices.Count == before)
            {
                if (r.Hint == null && r.Stage < stage) { _choices.Clear(); stage = r.Stage; }
                continue;
            }
            if (r.Stage < stage) { _choices.RemoveRange(0, before); stage = r.Stage; }
        }
        _current = _choices.Where(g => g.Rule.Key == _pendingTransition?.Key)
            .MinBy(g => Vec.DistanceSquared(player, g.Grid)) ?? ChooseFirst(player, marks);
        if (_current is not null) _pendingTransition = null;
        return _current?.Id;
    }

    // At most four parallel objectives in the catalog. For a complete local set,
    // enumerate orders through the remaining goals and on to the next exit.
    // These are grid distances; only the chosen leg is sent to the native A* worker.
    private Goal? ChooseFirst(Vec player, IReadOnlyList<Poe2Live.Landmark> marks)
    {
        if (_choices.Count == 0) return null;
        if (_choices.Count == 1) return _choices[0];
        var keys = _choices.Select(g => g.Rule.Key).ToHashSet();
        if (keys.Count != _choices.Count || keys.Count > 4)
            return _choices.MinBy(c => Vec.DistanceSquared(player, c.Grid));
        var exit = _rules.FirstOrDefault(r => r.Needs.Length > 0 &&
            r.Needs.Any(keys.Contains) && r.Needs.All(k => keys.Contains(k) || Known(k)));
        if (exit == null && _choices.All(g => g.Rule.Hint != null))
            exit = _rules.FirstOrDefault(r => r.Hint == null && !Done(r) && r.Needs.All(Eligible));
        Vec? end = null;
        if (exit != null)
            foreach (var m in marks)
                if (TileMatches(exit, m)) { end = m.Center; break; }
        float Cost(Vec from, int remaining)
        {
            if (remaining == 0) return end is Vec last ? Vec.Distance(from, last) : 0;
            var best = float.PositiveInfinity;
            for (int i = 0; i < _choices.Count; i++)
            {
                if ((remaining & (1 << i)) == 0) continue;
                Vec next = _choices[i].Grid;
                best = Math.Min(best, Vec.Distance(from, next) + Cost(next, remaining ^ (1 << i)));
            }
            return best;
        }
        int mask = (1 << _choices.Count) - 1;
        return _choices[Enumerable.Range(0, _choices.Count).MinBy(i =>
            (Vec.Distance(player, _choices[i].Grid) + Cost(_choices[i].Grid, mask ^ (1 << i)),
             Vec.DistanceSquared(player, _choices[i].Grid)))];
    }

    private static bool Matches(Rule r, Poe2Live.EntityDot e)
        => MetadataMatches(r, e.Metadata) && (r.Key != "letter" ||
            e.Id != 0 && e.Grid != Vec.Zero && (e.CanTarget != false || e.Opened));

    private string TrialKey(int i) => $"totems/{_instance}/{i}";

    private bool Done(Rule rule) => RewardObserved(rule.Key) || rule.Key switch
    {
        "venom" or "venomDoor" when VenomCollected => true,
        "letter" => !FindLetter,
        "finalBook" => !FinalBookPending,
        // With a complete bag the priority selector owns these NPCs, even
        // after an old visit marked them reached. History cannot recreate an item.
        _ when rule.HandIn != null => _townBagRead || Known(rule.Key) || rule.Key switch
        {
            "renly" or "una" or "kaimana" => !RequirementKnown(rule.HandIn[0]),
            "veronica" => !Known("G5_6"),
            _ => true
        },
        "vial" when Known("supplyClosed") => true,
        "ruby" when Known("titanDown") => true,
        "draven" or "asinia" or "gate" when _area == "G1_7" && RequirementKnown("lachlann") => true,
        "mausoleum" when Known("draven") => true,
        "tomb" when Known("asinia") => true,
        "mausoleumExit" or "tombExit" when _fighting => true,
        "tujen" when DarkMistsPending => true,
        "darkMists" when Known("JourneyEndAfflictionDemonBoss") || Known("BlindBeastSkillBook") => true,
        "armando" or "blight" when _legs.Contains("local/bossDown") => true,
        "chapel" when !_held.Contains("PrisonKey") => true,
        "barrens" or "wetlands" => Known("sanctum"),
        _ => Known(rule.Key)
    };
    private bool Eligible(string key) => key.StartsWith('!') ? !RequirementKnown(key[1..]) : RequirementKnown(key);

    private static bool MetadataMatches(Rule r, string metadata)
        => r.Match.Contains('|') ? r.Match.Split('|').Any(name => NameMatches(metadata, name))
            : NameMatches(metadata, r.Match);

    private static bool NameMatches(string metadata, string name)
    {
        var stem = Path.GetFileName(metadata.AsSpan());
        int instance = stem.IndexOf('@');
        if (instance >= 0) stem = stem[..instance];
        return stem.Equals(name.AsSpan(), StringComparison.OrdinalIgnoreCase);
    }
}
