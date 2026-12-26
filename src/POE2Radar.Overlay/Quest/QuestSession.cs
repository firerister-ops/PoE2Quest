using POE2Radar.Core;
using POE2Radar.Core.Game;
using CheckpointShortcut = POE2Radar.Core.Pathfinding.CheckpointShortcut;
using JourneyOptions = POE2Radar.Core.Pathfinding.JourneyOptions;
using JourneyLeg = POE2Radar.Core.Pathfinding.JourneyLeg;
using POE2Radar.Overlay.Native;
using POE2Radar.Overlay.Navigation;
using Vec = System.Numerics.Vector2;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("CampaignGuide.Tests")]

namespace POE2Radar.Overlay;

internal sealed class QuestSession(string config) : IQuestSession
{
    private volatile QuestSettings _settings = new();
    internal volatile QuestClient? Attached;
    public QuestSettings Settings { set => _settings = value; }

    public QuestClient[] Clients()
    {
        var clients = new List<QuestClient>();
        foreach (var name in ProcessHandle.ClientNames)
        {
            var processes = System.Diagnostics.Process.GetProcessesByName(name);
            try
            {
                foreach (var p in processes)
                {
                    try { clients.Add(new(p.Id, name, p.StartTime.ToUniversalTime())); }
                    catch (InvalidOperationException) { } // Closed while opening the list.
                }
            }
            finally { foreach (var p in processes) p.Dispose(); }
        }
        return clients.OrderBy(c => c.Pid).ToArray();
    }

    public void Run(QuestClient client, CancellationToken stop, Action<QuestView> update, Action toggleRoute, Action toggleFlasks)
    {
        var log = new QuestDiagnostics(config);
        log.Start(client.Pid);
        try { RunCore(client, stop, update, toggleRoute, toggleFlasks, log); }
        catch (Exception ex) { log.Error("session", ex); throw; }
        finally { Attached = null; log.Stop(); }
    }

    private static ProcessHandle Attach(QuestClient client)
    {
        if (client == QuestClient.Automatic)
            return ProcessHandle.AttachToPoE() ?? throw new InvalidOperationException("Игра Path of Exile 2 не найдена.");
        try { return ProcessHandle.AttachToProcess(client.Pid, client.Name); }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 87)
        {
            throw new InvalidOperationException($"Клиент PID {client.Pid} закрыт. Выберите другой клиент.", ex);
        }
    }

    private void RunCore(QuestClient client, CancellationToken stop, Action<QuestView> update, Action toggleRoute, Action toggleFlasks, QuestDiagnostics log)
    {
        using var process = Attach(client);
        using var game = System.Diagnostics.Process.GetProcessById(process.ProcessId);
        if (client != QuestClient.Automatic) client.VerifyStart(game.StartTime.ToUniversalTime());
        Attached = new QuestClient(process.ProcessId, process.ProcessName, game.StartTime.ToUniversalTime());
        log.Attached(process.ProcessId);
        var grants = new CampaignGrantLog(Path.Combine(Path.GetDirectoryName(process.ModulePath)!, "logs", "Client.txt"),
            process.ProcessId);
        var reader = new MemoryReader(process);
        string? error = null;
        var slot = Bootstrap.ResolveGameStateSlot(process, reader, message => error = message);
        if (stop.IsCancellationRequested) return;
        if (slot == 0) throw new InvalidOperationException(error);
        var live = new Poe2Live(reader, slot);
        var guide = new CampaignGuide(Path.Combine(config, "campaign"), game.StartTime.ToUniversalTime().Ticks) { ProgressError = log.Error };
        live.CustomLandmarkMatch = path => !guide.WantsTile(path) ? null :
            Path.GetFileNameWithoutExtension(path) == "Sinkhole_Surface_QuarterWalkable_01" ? "Passageway" : "";
        using var window = OverlayWindow.Create();
        using var renderer = new OverlayRenderer(window);
        using var route = new QuestRoute(log);
        RiverbankApproach? river = null;
        string? prisonLeg = null;
        string? excavationLeg = null;
        long bridgeRefreshAt = 0;
        Poe2Live.Landmark? forge = null;
        long prisonRefreshAt = 0;
        var hotkey = new RouteHotkey();
        var flaskHotkey = new RouteHotkey();
        nint hwnd = 0, lastPlayer = 0;
        var flasks = new AutoFlask(key => !stop.IsCancellationRequested && _settings.Flasks &&
            OverlayNative.IsForeground(hwnd) && Input.SendInputNative.TryTap(key));
        (nint Address, uint Hash, string Code, string Character, string League) zone = default;
        Poe2Live.TerrainData? terrain = null;
        long loadingSince = 0;
        float loadSeconds = 4;
        IReadOnlyList<Poe2Live.Landmark>? previousMarks = null;
        IReadOnlyList<Poe2Live.Landmark> displayMarks = [];
        var bell = new LighthouseBell();
        bool IncludeBell(string path) => LighthouseBell.Matches(path) || guide.WantsEntity(path);
        QuestView? previous = null;
        void Publish(QuestView view)
        {
            if (previous == view) return;
            previous = view;
            update(view);
        }

        while (!stop.IsCancellationRequested && window.PumpMessages())
        {
            if (game.HasExited) throw new InvalidOperationException("Игра закрыта.");
            if (hwnd == 0) hwnd = OverlayNative.FindWindowForProcess(process.ProcessId);
            var focused = OverlayNative.IsForeground(hwnd);
            if (hotkey.Pressed(focused, focused && OverlayNative.GetAsyncKeyState(RouteHotkey.Key) < 0))
                toggleRoute();
            bool toggle = flaskHotkey.Pressed(focused, focused && OverlayNative.GetAsyncKeyState(0x77) < 0); // F8
            if (toggle) toggleFlasks();
            if (!window.TrackGameWindow(hwnd))
            {
                hwnd = 0;
                log.Route("unavailable", "window-unavailable");
                renderer.Clear();
            }
            else if (!live.TryResolve(out var state, out var area, out var player) || !live.IsActiveGame(state))
            {
                if (loadingSince == 0 && lastPlayer != 0) loadingSince = Environment.TickCount64;
                lastPlayer = 0;
                log.Route("unavailable", "loading");
                grants.Reset(guide);
                guide.Enter("", 0);
                renderer.Clear();
                Publish(QuestView.Empty);
                previousMarks = null;
            }
            else
            {
                var settings = _settings;
                if (!toggle && focused && settings.Flasks)
                    flasks.Tick(settings, live.PlayerVitals(player), focused, Environment.TickCount64);
                var hash = live.AreaHash(area);
                var code = live.AreaCode(area);
                var character = live.PlayerName(player);
                var league = live.LeagueName(area);
                var identity = (area, hash, code, character, league);
                var changed = identity != zone;
                if (loadingSince != 0)
                {
                    float elapsed = (Environment.TickCount64 - loadingSince) / 1000f;
                    if (changed && elapsed is >= 0.5f and <= 30f) loadSeconds = loadSeconds * .75f + elapsed * .25f;
                    loadingSince = 0;
                }
                if (changed)
                {
                    zone = identity;
                    terrain = null;
                    river = null;
                    prisonLeg = null;
                    excavationLeg = null;
                    bridgeRefreshAt = 0;
                    forge = null;
                    previousMarks = null;
                    live.InvalidateLandmarks();
                }
                if (changed || player != lastPlayer)
                {
                    lastPlayer = player;
                    route.BeginVisit();
                }

                bool identified = guide.SelectCharacter(character, league);
                if (identified) guide.Enter(code, hash);
                if (changed && identified && code.Length > 0) log.Enter(guide.IsCampaign ? code : "other");
                var grid = live.PlayerGrid(player) ?? Vec.Zero;
                terrain ??= live.Terrain(area);
                var marks = live.Landmarks(area);
                if (!ReferenceEquals(previousMarks, marks))
                {
                    previousMarks = marks;
                    displayMarks = code switch
                    {
                        "G4_10" => DigsiteArena(marks, terrain, grid),
                        "G3_6_1" => marks.Where(m => !CampaignGuide.SearchTile(m)).ToArray(),
                        "G4_4_2" => marks.Where(m => m.Name != "Sinkhole_Quarter_BridgeDown_01").ToArray(),
                        "G5_11" => marks.Where(m => !CampaignGuide.EstateSearchTile(m.Name)).ToArray(),
                        "G5_1" => marks.Where(m => m.Name != "Town_Exit_Lower_02").Select(m => m.Name switch
                        {
                            "Boss_Arena_01" => m with { CuratedName = "Одиг" },
                            "CedrusLedgeFeature_01" => m with { CuratedName = "Седрус" },
                            _ => m
                        }).ToArray(),
                        "G5_town" or "G5_2" or "G5_3_1" or "G5_5" or "G5_6" or "G5_7" or "G5_8_2" or "G5_10"
                            or "G5_4" or "G5_13" => marks.Where(m => !guide.OriathAuxiliary(m.Name)).ToArray(),
                        _ => marks
                    };
                    displayMarks = displayMarks.Select(m => m with { CuratedName = guide.LandmarkLabel(m) }).ToArray();
                    bell.Reset(code, displayMarks);
                    if (code == "G4_10") forge = displayMarks.FirstOrDefault(m => m.ForgeRoom != null);
                }
                if (code == "G4_10") marks = displayMarks;
                bool scan = settings.Quests && guide.UsesEntities && !guide.CampaignFinished;
                bool locate = bell.NeedsScan(settings.Tiles, Environment.TickCount64);
                IReadOnlyList<Poe2Live.EntityDot> entities = scan
                    ? live.Entities(area, player, locate ? IncludeBell : guide.WantsEntity, grid)
                    : locate ? live.Entities(area, player, LighthouseBell.Matches, grid) : [];
                if (locate) displayMarks = bell.Refine(displayMarks, entities);
                bool automatic = settings.Quests && identified && !guide.InTrial;
                if (changed || !automatic || !guide.IsCampaign) grants.Reset(guide);
                if (automatic && !guide.CampaignFinished && (guide.IsCampaign || guide.NeedsCampaignCompletionCheck))
                {
                    var rewards = live.ReadCampaignRewards(state, out var treeOpen, out var weaponSetTotal);
                    if ((rewards != null || weaponSetTotal != null) &&
                        live.TryResolve(out var currentState, out var currentArea, out var currentPlayer) &&
                        currentState == state && currentArea == area && currentPlayer == player &&
                        live.PlayerName(currentPlayer) == character && live.LeagueName(currentArea) == league)
                    {
                        if (weaponSetTotal is int total) guide.ObserveWeaponSetTotal(total);
                        if (rewards != null && guide.IsCampaign)
                        {
                            guide.ObserveCampaignRewards(rewards);
                            log.Passives(treeOpen, rewards);
                        }
                    }
                }
                if (automatic && guide.IsCampaign && !guide.CampaignFinished)
                {
                    live.ObserveQuestItems(area, guide);
                    grants.Poll(guide, Environment.TickCount64);
                    live.ObserveTrackedReturns(state, guide);
                    if (terrain != null) guide.ObserveCheckpointApproaches(grid, entities, terrain);
                }
                var id = automatic ? guide.Next(grid, marks, entities, terrain) : null;
                var shipReturn = automatic && settings.Route && guide.CanReturnToShip
                    ? live.ShipReturn(state, window.Width, window.Height) : null;
                if (shipReturn != null) id = null;
                if (automatic && (guide.CoreActivated || guide.WaterwayPlateReached))
                {
                    terrain = live.Terrain(area);
                    route.BeginVisit();
                }
                var goal = bell.Refine(Resolve(id, marks, entities));
                if (goal?.Tile is { } labelledTile)
                    goal = goal with { Label = guide.LandmarkLabel(labelledTile) };
                if (code == "G4_5_2" && goal?.Tile?.Name == "PrisonerArena01")
                {
                    goal = PrisonApproach(goal, grid, entities);
                    bool atBarrier = route.EndGap > 4 && route.NearPathEnd(grid) && Environment.TickCount64 >= prisonRefreshAt;
                    if (prisonLeg != null && (prisonLeg != goal.Id || atBarrier))
                    {
                        prisonRefreshAt = Environment.TickCount64 + 1500;
                        terrain = live.Terrain(area) ?? terrain;
                        route.BeginVisit();
                    }
                    prisonLeg = goal.Id;
                }
                if (automatic && settings.Route && code == "G1_1" && guide.ObjectiveKey == "river" &&
                    goal?.Tile is { } camp && terrain != null)
                {
                    river ??= new RiverbankApproach();
                    goal = goal with { Grid = river.Resolve(camp, terrain, grid) };
                }
                if (goal == null && automatic && id != null && guide.StaticTarget(id) is Vec anchor)
                    goal = new(id, guide.ObjectiveText ?? "Цель маршрута", anchor);
                // The arena barrier can still be closed in the terrain captured on landing.
                // Refresh once after Torvian and again when the real exit replaces its tile.
                if (automatic && settings.Route && (code == "G4_8b" && guide.ObjectiveKey == "excavation" ||
                    code == "G5_1" && guide.ObjectiveKey is "afterOdyg" or "enterHideaway") &&
                    goal != null && excavationLeg != goal.Id)
                {
                    excavationLeg = goal.Id;
                    terrain = live.Terrain(area) ?? terrain;
                    route.BeginVisit();
                }
                var compassGoal = goal;
                if (automatic && settings.Route && bridgeRefreshAt != long.MaxValue && guide.ObjectiveKey == "excavatedSite" &&
                    goal != null && forge is { ForgeRoom: { } room } arena && terrain != null)
                {
                    // Rejoining in the far room can put the player on the opposite
                    // side when both outer edges are sealed. Trust the observed NPC.
                    if (Vec.DistanceSquared(goal.Grid,arena.Center) < Vec.DistanceSquared(goal.Grid,room))
                        (room,arena) = (arena.Center,arena with { Center = room });
                    if (Environment.TickCount64 >= bridgeRefreshAt)
                    {
                        var strip = new Poe2Live.TileFootprint((int)Math.Min(arena.Center.X,room.X)-23,
                            (int)Math.Min(arena.Center.Y,room.Y)-23,(int)Math.Abs(room.X-arena.Center.X)+47,
                            (int)Math.Abs(room.Y-arena.Center.Y)+47);
                        var fresh = live.RefreshBridge(area,terrain,strip);
                        if (!ReferenceEquals(fresh,terrain)) route.Reset();
                        terrain = fresh;
                        bridgeRefreshAt = Environment.TickCount64 + 750;
                    }
                    var end = BridgeEnd(terrain, arena.Center, room, grid);
                    if (end != null) goal = goal with { Grid = end.Value };
                    else bridgeRefreshAt = long.MaxValue;
                }
                var journey = automatic && settings.Route && goal != null
                    ? guide.Journey(false, loadSeconds) : null;
                if (journey is { } possible && live.CanCreateTownPortal(state))
                    journey = possible with { PortalAvailable = true };
                var points = route.Advance(grid, settings.Route ? goal : null, terrain,
                    automatic ? guide.Checkpoints : null, journey);
                bool viaTown = route.Leg == JourneyLeg.TownPortal;
                bool viaWaypoint = route.Leg == JourneyLeg.Waypoint;
                var journeyCue = journey is { } chosen
                    ? viaTown ? new CampaignCue(null, "Через портал к путевой точке → " + chosen.Name)
                    : viaWaypoint ? new CampaignCue(chosen.Destination, "Сюда · " + chosen.Name) : (CampaignCue?)null
                    : null;
                if (journey == null || route.State != "planning")
                    guide.ObserveJourneyChoice(viaTown ? journey?.Destination : null);
                var journeyTitle = viaTown ? journeyCue?.Label : viaWaypoint ? "Путевая точка → " + journey?.Name : null;
                var objectiveKey = viaTown ? "journeyPortal" : viaWaypoint ? "journeyWaypoint" :
                    automatic ? guide.ObjectiveKey : null;
                log.Goal(objectiveKey);
                var shortcut = route.Shortcut;
                var routeGoal = shortcut is { } warp
                    ? new Objective("checkpoint:" + warp.From.Id, "Чекпоинт", new(warp.From.ApproachX, warp.From.ApproachY))
                    : viaWaypoint && journey?.Waypoint is { } local ? new Objective("journeyWaypoint", "Путевая точка", new(local.x, local.y))
                    : viaTown ? null : goal;
                var checkpointHint = shortcut is { } warpStep
                    ? (Vec.DistanceSquared(grid, new(warpStep.From.X, warpStep.From.Y)) <= 23 * 23
                        ? "Откройте чекпоинт · " : "Через чекпоинт · ")
                    : null;
                Publish(new QuestView(character.Length == 0 ? "—" : character,
                    settings.Language == "ru" ? live.AreaName(area) : ZoneGuide.Shared.Area(code)?.Name ?? live.AreaName(area),
                    checkpointHint + (shipReturn?.Label ?? journeyTitle ?? (automatic ? guide.ObjectiveText : null) ?? goal?.Label ?? "—")));
                var stateCode = !settings.Route ? "line-disabled" :
                    !settings.Quests ? "quests-disabled" :
                    !identified ? "identity-unavailable" :
                    goal == null && id != null ? "unresolved-target" :
                    goal == null && automatic && guide.ObjectiveText != null ? "hint-only" :
                    route.State;
                var hidden = !live.IsActiveGame(state) ? "loading" :
                    code.Length == 0 ? "zone-unavailable" : grid == Vec.Zero ? "position-unavailable" :
                    !focused ? "background" : null;
                if (hidden != null)
                {
                    renderer.Clear();
                    log.Route(stateCode, hidden, routeGoal, points.Count, endGap: route.EndGap, reason: route.NoPathReason);
                }
                else
                {
                    bool covered = live.NavigationCovered(state);
                    var map = covered ? default : live.ReadMap(state, area);
                    if (!covered && !map.IsVisible && points.Count != 0)
                        map = map with { Corner = live.ReadCornerMap(window.Width, window.Height) };
                    var compassTarget = settings.Route && settings.Navigation == NavigationMode.Compass && grid != Vec.Zero && !viaTown
                        ? shortcut is { } jump ? new Vec(jump.From.X, jump.From.Y) : viaWaypoint ? routeGoal?.Grid : compassGoal?.Grid
                        : null;
                    var world = !covered && !map.IsVisible && (points.Count != 0 || compassTarget != null);
                    var cue = automatic && settings.Route ? journeyCue ?? guide.TravelCue() : null;
                    var highlight = automatic && settings.Route && guide.IsCampaign
                        ? live.ReadTravelHighlight(state, cue.GetValueOrDefault(), window.Width, window.Height, guide) : null;
                    if (shipReturn != null)
                    {
                        cue = null;
                        highlight = covered ? null : shipReturn;
                    }
                    var (caption, portal) = PortalCaption(cue, highlight);
                    var camera = world ? live.CameraMatrix(state) : null;
                    var objective = shipReturn?.Label ?? journeyTitle ?? (automatic ? guide.ObjectiveText ?? cue?.Label ?? goal?.Label : null);
                    if (objective != null) objective = checkpointHint + objective;
                    var hint = caption ?? (automatic && settings.Route ? guide.SearchHint : null);
                    var itemHint = automatic ? guide.ItemHint : null;
                    var barTop = (objective ?? hint ?? itemHint) == null ? (float?)null :
                        live.ReadExperienceBarTop(state, window.Height);
                    renderer.Draw(grid, map, hash, settings.Reveal ? terrain : null,
                        settings.Tiles ? displayMarks : [], points, world ? live.PlayerWorld(player) : null,
                        camera, highlight, hint, objective, barTop, shortcut,
                        itemHint, automatic ? guide.SearchAreas : null,
                        settings.Navigation, settings.EffectiveLineSize, settings.EffectiveCompassSize, settings.EffectiveIconSize,
                        shipReturn != null ? "ship" : objectiveKey, compassTarget,
                        automatic && (code.StartsWith("G5_", StringComparison.Ordinal) || guide.ObjectiveKey == "tribe" ||
                            settings.Route && guide.ObjectiveKey is "finalBook" or "shambrin")
                            ? compassGoal?.Grid : null, settings.Language);
                    var view = covered ? "screen" : map.IsVisible ? "map" : world && camera == null ? "camera-unavailable" :
                        world && renderer.DrawnSegments == 0 ? "no-projected-segment" : "world";
                    log.Route(stateCode, view, routeGoal, points.Count, renderer.DrawnSegments, route.EndGap, route.NoPathReason, portal,
                        automatic && map.IsVisible && guide.SearchAreas.Count > 0 ? guide.SearchAreas : null, renderer.CornerSegments);
                }
                if (route.ConsumeTerrainRefresh(code is "G3_17" or "G4_5_2" || code == "G4_8b" && guide.ObjectiveKey == "excavation", Environment.TickCount64) &&
                    live.Terrain(area) is { } refreshed)
                {
                    terrain = refreshed;
                    route.Reset();
                }
            }
            if (stop.WaitHandle.WaitOne(25)) return;
        }
    }

    internal static (string? Caption, string? Portal) PortalCaption(CampaignCue? cue, Poe2Live.TravelHighlight? highlight)
    {
        if (cue is not { Area: null } home) return (null, null);
        return highlight == null ? (home.Label, "caption") : (null, "button");
    }

    internal static Vec? BridgeEnd(Poe2Live.TerrainData terrain, Vec arena, Vec room, Vec player)
    {
        var axis = Vec.Normalize(room-arena);
        var side = new Vec(-axis.Y,axis.X);
        int start = Math.Max(0,(int)Vec.Dot(player-arena,axis));
        int length = (int)Vec.Distance(arena,room);
        Vec? last = null;
        // A straight strip through the bridge. A gap must not be skipped
        // merely because the destination chamber already has walkable cells.
        for (int n=start; n<length; n++)
        {
            var p = arena+axis*n;
            bool open = false;
            for (int i=0; i<=20; i++)
            {
                var cell = p+side*((i+1)/2*(i%2 == 0 ? 1 : -1));
                int x = (int)cell.X, y = (int)cell.Y;
                if ((uint)x >= terrain.Width || (uint)y >= terrain.Height || terrain.Walkable[y*terrain.Width+x]==0) continue;
                open = true;
                last = cell;
                break;
            }
            if (!open) return last ?? p;
        }
        return null;
    }

    internal static IReadOnlyList<Poe2Live.Landmark> DigsiteArena(IReadOnlyList<Poe2Live.Landmark> marks,
        Poe2Live.TerrainData? terrain, Vec player)
    {
        for (int i = 0; i < marks.Count; ++i)
        {
            if (marks[i] is not { Name: "BossArena_Forge_PCR_01", Footprint: { } b }) continue;
            // The 36 x 15 feature contains both the fight and the forge beyond it.
            // In the recorded fight the arena gates are 67 and 227 cells from
            // the entrance edge. Determine that edge before the boss streams in.
            bool horizontal = b.Width > b.Height;
            int length = Math.Max(b.Width,b.Height), width = Math.Min(b.Width,b.Height);
            if (length != 36*23 || width != 15*23) continue;
            int CrossingCount(int edge, int outside)
            {
                if (terrain == null) return 0;
                bool Open(int along, int across)
                {
                    int x = b.Left + (horizontal ? along : across);
                    int y = b.Top + (horizontal ? across : along);
                    return (uint)x < terrain.Width && (uint)y < terrain.Height && terrain.Walkable[y*terrain.Width+x] != 0;
                }
                int count = 0;
                for (int n=0; n<width; ++n)
                    if (Open(edge,n) && Open(outside,n)) count++;
                return count;
            }
            int low = CrossingCount(0,-1), high = CrossingCount(length-1,length);
            bool reverse = high > low || high == low &&
                (horizontal ? player.X > b.Left + length/2 : player.Y > b.Top + length/2);
            int middle = reverse ? length-147 : 147;
            var center = new Vec(b.Left,b.Top) + (horizontal ? new Vec(middle,width/2f) : new Vec(width/2f,middle));
            var result = marks.ToArray();
            // Recorded mentor position is six tiles from the far edge.
            int far = reverse ? 138 : length-138;
            var room = new Vec(b.Left,b.Top) + (horizontal ? new Vec(far,width/2f) : new Vec(width/2f,far));
            result[i] = marks[i] with { Center = center, ForgeRoom = room,
                Footprint = new((int)center.X-80,(int)center.Y-80,160,160) };
            return result;
        }
        return marks;
    }

    internal static Objective PrisonApproach(Objective goal, Vec player, IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        // Doors stream in out of order. Pick the outermost door still ahead
        // along the approach to the arena, independent of the layout rotation.
        if (goal.Tile is not { Name: "PrisonerArena01", Footprint: { } arena } || arena.Contains(player))
            return goal;
        var next = goal;
        float outermost = 0;
        foreach (var door in entities)
        {
            if (door.Grid == Vec.Zero || !door.Metadata.EndsWith("/PrisonBossDoor", StringComparison.Ordinal)) continue;
            var outward = door.Grid - goal.Grid;
            if (Vec.Dot(player - door.Grid, outward) < 0 || outward.LengthSquared() <= outermost) continue;
            outermost = outward.LengthSquared();
            next = goal with { Id = "door:" + door.Id, Grid = door.Grid };
        }
        return next;
    }

    internal static Objective? Resolve(string? id, IReadOnlyList<Poe2Live.Landmark> marks,
        IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        if (id is null) return null;
        if (id.StartsWith("t:", StringComparison.Ordinal))
        {
            foreach (var m in marks)
                if (id.AsSpan(2).SequenceEqual(m.Key)) return new(id, m.CuratedName ?? m.Name, m.Center, m);
        }
        else if (id.StartsWith("e:", StringComparison.Ordinal) && uint.TryParse(id.AsSpan(2), out uint number))
        {
            foreach (var entity in entities)
                if (entity.Id == number) return new(id, EntityLabel(entity), entity.Grid);
        }
        return null;
    }

    private static string EntityLabel(Poe2Live.EntityDot entity)
    {
        if (entity.Category == Poe2Live.EntityCategory.Transition ||
            Path.GetFileName(entity.Metadata).StartsWith("AreaTransition", StringComparison.Ordinal))
            return "Переход";
        var name = entity.ItemName ?? EntityNameResolver.Shared.Resolve(entity.Metadata);
        if (!string.IsNullOrWhiteSpace(name) && !name.StartsWith("[DNT", StringComparison.Ordinal)) return name;
        return entity.Category switch
        {
            Poe2Live.EntityCategory.Npc => "Персонаж",
            Poe2Live.EntityCategory.Monster => "Противник",
            Poe2Live.EntityCategory.Chest => "Сундук",
            _ => "Цель маршрута"
        };
    }
}

internal struct RouteHotkey
{
    internal const int Key = 0xC0; // VK_OEM_3 (backtick / Ё)
    private bool _armed;

    internal bool Pressed(bool focused, bool down)
    {
        // Require a release in this client after Start or a focus change.
        bool pressed = focused && down && _armed;
        _armed = focused && !down;
        return pressed;
    }
}

internal sealed class LighthouseBell
{
    private int _index;
    private string? _id;
    private Vec? _position;
    private long _nextScan;

    internal static bool Matches(string path) =>
        path.StartsWith("Metadata/Terrain/Gallows/Act4/4_8b/Objects/Bell", StringComparison.OrdinalIgnoreCase);

    internal void Reset(string area, IReadOnlyList<Poe2Live.Landmark> marks)
    {
        _id = null;
        _position = null;
        _nextScan = 0;
        if (area != "G4_8b") return;
        for (int i = 0; i < marks.Count; ++i)
            if (marks[i] is { CuratedName: "Bell - Currency", Footprint: not null })
            {
                _index = i;
                _id = "t:" + marks[i].Key;
                return;
            }
    }

    internal bool NeedsScan(bool tiles, long now)
    {
        if (_id == null || _position != null || !tiles || now < _nextScan) return false;
        _nextScan = now + 500;
        return true;
    }

    internal IReadOnlyList<Poe2Live.Landmark> Refine(IReadOnlyList<Poe2Live.Landmark> marks,
        IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        if (_id == null || marks[_index].Footprint is not { } bounds) return marks;
        foreach (var e in entities)
        {
            if (e.Grid == Vec.Zero || !bounds.Contains(e.Grid) || !Matches(e.Metadata)) continue;
            _position = e.Grid;
            // Only the display copy moves. The tile key still resolves the automatic route.
            var display = marks.ToArray();
            display[_index] = display[_index] with { Center = e.Grid };
            return display;
        }
        return marks;
    }

    internal Objective? Refine(Objective? goal) => goal != null && goal.Id == _id && _position is { } p
        ? goal with { Grid = p } : goal;
}

internal sealed record Objective(string Id, string Label, Vec Grid, Poe2Live.Landmark? Tile = null);

internal sealed class QuestRoute(QuestDiagnostics? log = null) : IDisposable
{
    private readonly BackgroundReplanner _planner = new();
    private RouteTracker _tracker = new();
    private string? _target;
    private int _revision;
    private Vec _previousPlayer;
    public CheckpointShortcut? Shortcut { get; private set; }
    public JourneyLeg Leg { get; private set; }
    private JourneyOptions? _journey;
    private Poe2Live.TerrainData? _journeyTerrain;
    private Vec _portalPlanFrom;
    private bool _canRefreshTerrain;
    private long _chambersRetryAt;
    private Vec _chambersRetryPosition;

    // A respawn can reuse the same zone and target. The first terrain snapshot
    // can still be disconnected, even though its dimensions are valid.
    public void BeginVisit()
    {
        Reset();
        _canRefreshTerrain = true;
        _chambersRetryAt = 0;
    }

    public bool ConsumeTerrainRefresh(bool chambers = false, long now = 0)
    {
        if (NoPathReason is not ("disconnected-goal" or "disconnected-goal-window")) return false;
        // In the Black Chambers both initial reads can precede the walk grid update.
        // Allow one settled read, then only re-arm after moving a full terrain tile.
        if (!_canRefreshTerrain)
        {
            if (!chambers || now < _chambersRetryAt) return false;
            if (_chambersRetryAt == 0 && Vec.DistanceSquared(_previousPlayer, _chambersRetryPosition) < 23*23)
                return false;
            _chambersRetryAt = 0;
        }
        else if (chambers) _chambersRetryAt = now + 1500;
        _chambersRetryPosition = _previousPlayer;
        _canRefreshTerrain = false;
        return true;
    }

    private string _result = "planning";
    private string? _noPathReason;
    public string? NoPathReason => State == "no-path" ? _noPathReason : null;
    public string State { get; private set; } = "no-target";
    public double? EndGap { get; private set; }
    public bool NearPathEnd(Vec player) => _tracker.CurrentPoints is { Count: > 0 } path &&
        Vec.DistanceSquared(player, new(path[^1].x, path[^1].y)) <= 12 * 12;

    public void Reset()
    {
        _target = null;
        _previousPlayer = Vec.Zero;
        Shortcut = null;
        Leg = JourneyLeg.Direct;
        _journey = null;
        _journeyTerrain = null;
        _revision++;
        _noPathReason = null;
        _result = "planning";
        EndGap = null;
        _tracker = new();
    }

    public IReadOnlyList<(int x, int y)> Advance(Vec player, Objective? goal, Poe2Live.TerrainData? terrain,
        IReadOnlyList<CampaignCheckpoint>? checkpoints = null, JourneyOptions? journey = null)
    {
        // A warp can keep the quest, instance and even the loaded player object.
        var arrival = Shortcut is { } active ? new Vec(active.To.ApproachX, active.To.ApproachY) : (Vec?)null;
        bool reachedArrival = arrival is { } point && Vec.DistanceSquared(player, point) <= 23 * 23 &&
            Vec.DistanceSquared(_previousPlayer, point) > 23 * 23;
        if (_target != goal?.Id || _journey != journey || journey != null && !ReferenceEquals(_journeyTerrain, terrain) || reachedArrival ||
            _previousPlayer != Vec.Zero && Vec.DistanceSquared(player, _previousPlayer) > 96 * 96)
        {
            Reset();
            _target = goal?.Id;
            _journey = journey;
            _journeyTerrain = terrain;
        }
        _previousPlayer = player;
        if (goal is null || terrain is null || player == Vec.Zero)
        {
            State = goal is null ? "no-target" : terrain is null ? "terrain-unavailable" : "position-unavailable";
            EndGap = null;
            return [];
        }
        var request = _revision.ToString();
        if (_planner.TryDrainResults(out var results))
            foreach (var result in results)
                if (result.TargetId == request)
                {
                    _noPathReason = result.NoPathReason;
                    Shortcut = result.Shortcut;
                    Leg = result.Leg;
                    if (result.Failure != null) log?.Error("planner", result.Failure);
                    _result = result.Failure != null ? "planner-error" :
                        Leg == JourneyLeg.TownPortal ? "portal-transfer" : result.Waypoints.Count == 0 ? "no-path" : "ready";
                    _tracker.ApplyResult(result.Waypoints, new Vec(result.Goal.x, result.Goal.y));
                }
        var cells = new POE2Radar.Core.Pathfinding.TerrainCellReader(terrain);
        _tracker.Maintain(player, cells);
        Vec leg = Shortcut is { } warp ? new(warp.From.ApproachX, warp.From.ApproachY)
            : Leg == JourneyLeg.Waypoint && journey?.Waypoint is { } wp ? new(wp.x,wp.y) : goal.Grid;
        if (!_tracker.ReplanInFlight && (Leg != JourneyLeg.TownPortal || Vec.DistanceSquared(player, _portalPlanFrom) > 23 * 23) &&
            _tracker.ShouldReplan(player, leg))
        {
            _tracker.MarkReplanRequested(player);
            _portalPlanFrom = player;
            // Only approximate landmark centres get a wider search. Preserve
            // precise entity, river, prison door and corrected bell positions.
            int radius = 0;
            if (goal.Tile is { } tile && tile.Center == goal.Grid)
            {
                if (tile.Footprint is { } bounds)
                    radius = Math.Max(46, Math.Max(bounds.Width, bounds.Height) / 2 + 23);
                if (tile.Name == "TwilightExit_03") radius = Math.Max(radius, 138);
            }
            _planner.Enqueue(new(request, terrain, ((int)player.X, (int)player.Y), ((int)goal.Grid.X, (int)goal.Grid.Y),
                checkpoints, goal.Tile?.Name == "PrisonerArena01", radius, journey));
        }
        var points = _tracker.CurrentPoints;
        // Maintain discards a nonempty route if the next segment crosses a wall.
        State = points.Count == 0 && _result == "ready" ? "segment-blocked" : _result;
        EndGap = points.Count == 0 ? null :
            Math.Round(Vec.Distance(leg, new Vec(points[^1].x, points[^1].y)), 2);
        return points;
    }

    public void Dispose() => _planner.Dispose();
}
