using System.IO;
using System.Text.Json;
using POE2Radar.Core.Game;
using POE2Radar.Core.Pathfinding;
using POE2Radar.Overlay;
using V = System.Numerics.Vector2;

internal static class CheckpointChecks
{
    internal static async Task Run(string directory, Action<bool, string> check)
    {
        const int edge = 1600;
        var terrain = new Poe2Live.TerrainData(Enumerable.Repeat((byte)1, edge * edge).ToArray(), edge, edge);
        const uint instance = 91;
        const long game = 13824;
        CampaignGuide Open(long session, uint id)
        {
            var guide = new CampaignGuide(directory, session);
            guide.SelectCharacter("CheckpointFixture", "Recorded");
            guide.Enter("G1_11", id);
            return guide;
        }

        // PoeScope visit #42, with the two checkpoint entities on either side of the recorded warp.
        using var snapshot = JsonDocument.Parse("""
            {"pointsOfInterest":[
             {"EntityId":81,"Metadata":"Metadata/MiscellaneousObjects/Waypoint","ObservedInFrame":true,"CanTarget":true,"Position":{"X":1466,"Y":1494}},
             {"EntityId":82,"Metadata":"Metadata/MiscellaneousObjects/Checkpoint","ObservedInFrame":true,"CanTarget":true,"Position":{"X":1481,"Y":1540}},
             {"EntityId":79,"Metadata":"Metadata/MiscellaneousObjects/Checkpoint","ObservedInFrame":true,"CanTarget":true,"Position":{"X":394,"Y":822}}]}
            """);
        var guide = Open(game, instance);
        var scene = new RecordedScene(guide, "G1_11");
        scene.Observe(snapshot.RootElement);
        guide.ObserveCheckpointApproaches(new(1400, 1440), scene.Entities, terrain);
        check(scene.Entities.Length == 3 && guide.Checkpoints.Count == 0,
            "PoeScope checkpoint observation supplies coordinates but not discovery");
        guide.ObserveCheckpointApproaches(new(1471, 1522),
            scene.Entities.Select(e => e with { CanTarget = false }).ToArray(), terrain);
        check(guide.Checkpoints.Count == 0, "an unavailable checkpoint remains out of the route after approach");
        guide.ObserveCheckpointApproaches(new(1466, 1494), scene.Entities, terrain);
        guide.ObserveCheckpointApproaches(new(1471, 1522), scene.Entities, terrain);
        guide.ObserveCheckpointApproaches(new(412, 822), scene.Entities, terrain);
        check(guide.Checkpoints.Count == 3 && guide.Checkpoints.Count(p => p.IsWaypoint) == 1,
            "a witnessed approach records each qualified waypoint and checkpoint");

        var tile = new Poe2Live.Landmark("Bramble_Cnr_transition_01", "Bramble_Cnr_transition_01.tdt", new(369, 778), 9);
        guide.ObserveItems(["SpiritDraught1"]);
        guide.SetProgress("crowbell", true);
        guide.Next(new(412, 822), [tile], []);
        guide.Enter("G1_town", 92);
        var townWaypoint = new Poe2Live.EntityDot(7, 0, new(282, 252), default, default,
            "Metadata/MiscellaneousObjects/Waypoint", 0, 0, true, 0, default, false);
        check(guide.Checkpoints.Count == 0 && guide.Next(new(306, 250), [], [townWaypoint]) == "e:7" &&
            guide.TravelCue()?.Area == "G1_11", "town relog offers a waypoint and no local warp");
        guide = Open(game, instance);
        check(guide.Checkpoints.Count == 3 && guide.Next(new(1466, 1494), [tile], []) == "t:" + tile.Key,
            "same-instance helper restart preserves points and the farm objective");
        var planner = new PathPlanner();
        var restored = guide.Checkpoints;
        var fast = CheckpointPath.Plan(planner, terrain, (1466, 1494), (369, 778), restored);
        check(fast.Shortcut is { From.Id: 82, To.Id: 79 } &&
            fast.Path.Count > 0 && fast.Path[^1] == (1471, 1522), "Hunting Grounds shortcut uses both legs and reaches the source");
        var arrived = CheckpointPath.Plan(planner, terrain, (412, 822), (369, 778), restored);
        check(arrived.Shortcut == null && arrived.Path[^1] == (369, 778), "arrival favours the last short walk to the goal");
        using var route = new QuestRoute();
        var objective = new Objective("farm", "Ogham Farmlands", tile.Center);
        var beforeJump = await PlanAt(new(1466, 1494));
        check(route.Shortcut is { To.Id: 79 } && beforeJump[^1] == (1471, 1522),
            "overlay follows the approach leg before the warp");
        var afterJump = await PlanAt(new(412, 822));
        check(route.Shortcut == null && afterJump[^1] == (369, 778),
            "same-instance warp clears the old leg and resumes the saved objective");

        async Task<IReadOnlyList<(int x, int y)>> PlanAt(V position)
        {
            for (int attempt = 0; attempt < 100; attempt++)
            {
                var path = route.Advance(position, objective, terrain, restored);
                if (path.Count != 0) return path;
                await Task.Delay(20);
            }
            throw new InvalidOperationException("Checkpoint route did not finish its background plan.");
        }
        var wpOnly = CheckpointPath.Plan(planner, terrain, (1466, 1494), (369, 778),
            restored.Where(p => p.Id != 82 && p.Id != 79).ToArray());
        check(wpOnly.Shortcut == null, "one discovered point cannot produce a warp");

        var mini = new Poe2Live.TerrainData(Enumerable.Repeat((byte)1, 400 * 80).ToArray(), 400, 80);
        CampaignCheckpoint[] close = [new(1, false, 40, 35, 40, 35), new(2, false, 90, 35, 90, 35)];
        var walk = CheckpointPath.Plan(planner, mini, (35, 35), (95, 35), close);
        check(walk.Shortcut == null && walk.Path[^1] == (95, 35), "warp time must be beaten, even with no walls");
        // Source is across a sealed wall. It is closer by Euclidean distance but unreachable.
        for (int y = 0; y < mini.Height; y++) mini.Walkable[y * mini.Width + 15] = 0;
        CampaignCheckpoint[] across = [new(1, false, 14, 35, 14, 35), new(2, true, 330, 35, 330, 35)];
        var blocked = CheckpointPath.Plan(planner, mini, (25, 35), (340, 35), across);
        check(blocked.Shortcut == null && blocked.Path.Count > 0, "an impassable first leg falls back to walking");
        mini.Walkable[35 * mini.Width + 15] = 1;
        var through = CheckpointPath.Plan(planner, mini, (25, 35), (340, 35), across);
        check(through.Shortcut is { To.IsWaypoint: true }, "a local checkpoint can shorten the route to a waypoint");

        var options = new JourneyOptions("G5_16", "Square", null, true, 4, 5);
        var shortExit = CheckpointPath.PlanJourney(planner, mini, (35, 35), (95, 35), close, options);
        check(shortExit.Leg == JourneyLeg.Direct && shortExit.Shortcut == null,
            "journey chooses a nearby exit before paying the town transfer cost");
        var viaWaypoint = CheckpointPath.PlanJourney(planner, mini, (35, 35), (385, 35), null,
            options with { Waypoint = (50, 35) });
        check(viaWaypoint.Leg == JourneyLeg.Waypoint && viaWaypoint.Path[^1] == (50, 35),
            "journey prefers a closer local waypoint to the same destination");
        for (int y = 0; y < mini.Height; y++) mini.Walkable[y * mini.Width + 200] = 0;
        var viaTown = CheckpointPath.PlanJourney(planner, mini, (35, 35), (385, 35), null, options);
        check(viaTown.Leg == JourneyLeg.TownPortal && viaTown.Path.Count == 0,
            "an available portal replaces a disconnected exit");
        var withoutPortal = CheckpointPath.PlanJourney(planner, mini, (35, 35), (385, 35), null,
            options with { PortalAvailable = false });
        check(withoutPortal.Leg == JourneyLeg.Direct && withoutPortal.Path.Count == 0,
            "an unavailable portal is excluded");
        CampaignCheckpoint[] jumpPoints = [new(10, false, 40, 35, 40, 35), new(11, false, 380, 35, 380, 35)];
        var viaCheckpoint = CheckpointPath.PlanJourney(planner, mini, (35, 35), (385, 35), jumpPoints, options);
        check(viaCheckpoint.Leg == JourneyLeg.Direct && viaCheckpoint.Shortcut is { From.Id:10, To.Id:11 },
            "two discovered checkpoints beat a longer town transfer");

        var highlight = OverlayRenderer.CheckpointHighlight(restored.Single(p => p.Id == 79),
            new(1466, 1494), new(810, 435), 0.25f, 1620, 910);
        check(highlight is { Label: "Сюда · чекпоинт" } &&
            OverlayRenderer.CheckpointHighlight(restored.Single(p => p.Id == 79),
                new(1466, 1494), new(810, 435), 4f, 1620, 910) == null,
            "highlight projects the recorded destination into the local map and rejects offscreen positions");
        check(Open(game, instance + 1).Checkpoints.Count == 0 && Open(game + 1, instance).Checkpoints.Count == 0,
            "restart or a new instance never reuses stale checkpoint availability");
    }
}
