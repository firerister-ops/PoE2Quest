using POE2Radar.Core.Game;
using POE2Radar.Core.Pathfinding;
using POE2Radar.Overlay;
using V = System.Numerics.Vector2;

internal static class RiverbankChecks
{
    internal static void Run(Action<bool, string> check, string directory)
    {
        // Recorded 6 x 12 tile footprint. Synthetic corridors reproduce the
        // live offset without shipping any character or terrain capture.
        const int w = 1588, h = 1587;
        var tiles = (from y in Enumerable.Range(6, 12)
                     from x in Enumerable.Range(57, 6) select (x, y)).ToArray();
        var camp = new Poe2Live.Landmark("EncampmentFront_01", "Lumbermill/EncampmentFront_01.tdt",
            new V(1368.5f, 264.5f), tiles.Length) { RiverTiles = tiles };
        var grid = new Poe2Live.TerrainData(new byte[w * h], w, h);
        V start = new(284, 1141);
        for (int y = 301; y <= 1141; y++) grid.Walkable[y * w + 284] = 1;
        for (int x = 284; x <= 1349; x++) grid.Walkable[301 * w + x] = 1;
        var planner = new PathPlanner();
        check(planner.Plan(grid, (284, 1141), (1368, 264)).Count == 0 &&
              planner.LastFailure == "blocked-goal-window", "river: reproduce blocked camp center");
        var resolver = new RiverbankApproach();
        var approach = resolver.Resolve(camp, grid, start);
        var path = planner.Plan(grid, (284, 1141), ((int)approach.X, (int)approach.Y));
        check(approach == new V(1349, 301) && path.Count > 1 && path[^1] == (1349, 301),
            "river: actual tile footprint yields a reachable approach");
        check(new RiverbankApproach().Resolve(camp, grid, start) == approach &&
            QuestSession.Resolve("t:" + camp.Key, [camp], [])?.Grid == camp.Center,
            "river: cold restart recomputes approach, manual tile keeps original center");
        var island = new Poe2Live.TerrainData((byte[])grid.Walkable.Clone(), w, h);
        island.Walkable[265 * w + 1369] = 1;
        check(resolver.Resolve(camp, island, start) == approach,
            "river: skip isolated diagonal neighbor of the blocked center");
        var clear = new Poe2Live.TerrainData(Enumerable.Repeat((byte)1,w*h).ToArray(), w, h);
        check(resolver.Resolve(camp, clear, start) == camp.Center,
            "river: new terrain with reachable center invalidates the old approach");
        var outside = camp with { RiverTiles = [(60, 6)] };
        check(new RiverbankApproach().Resolve(outside, grid, start) == camp.Center &&
              new RiverbankApproach().Resolve(camp with { RiverTiles = null }, grid, start) == camp.Center,
            "river: no foreign tile or invented endpoint");
        var guide = new CampaignGuide(directory);
        guide.SelectCharacter("River", "Test");
        guide.Enter("G1_1", 1);
        const string boss = "Metadata/Monsters/SwollenMiller/SwollenMillerBoss@1";
        const string quest = "Reaching Clearfell";
        const string kill = "Kill the Bloated Miller and end his rage";
        const string enter = "Enter the logging encampment";
        var alive = new Poe2Live.EntityDot(58, 0, new(1298, 306), default, default, boss, 435, 435,
            false, 0, default, false);
        check(guide.UsesEntities && guide.WantsEntity(boss) && !guide.WantsEntity(boss.Replace("Boss", "BossMap")),
            "river: read only the campaign Miller");
        check(guide.Next(start, [outside], []) == null && guide.ObjectiveText == "Убейте Миллера",
            "river: no fabricated spawn or exit on an unknown footprint");
        var spawn = guide.Next(start, [camp], []);
        check(spawn != null && guide.StaticTarget(spawn) == new V(1314, 305) && guide.ObjectiveKey == "miller",
            "river: recorded approach before boss streams");
        guide.ObserveQuestStep(quest, kill);
        var id = guide.Next(approach, [camp], [alive]);
        check(id == "e:58" && QuestSession.Resolve(id, [camp], [alive])?.Grid == alive.Grid &&
            guide.ObjectiveText == "Убейте Миллера", "river: live Miller overrides gate even at camp");
        var moving = alive with { Grid = new(1259, 266), HpCur = 279 };
        var moved = guide.Next(alive.Grid, [camp], [moving]);
        check(moved == id && QuestSession.Resolve(moved, [camp], [moving])?.Grid == moving.Grid,
            "river: follow movement during fight");
        var lost = guide.Next(moving.Grid, [camp], []);
        check(lost != null && guide.StaticTarget(lost) == moving.Grid && guide.ObjectiveKey == "miller",
            "river: missing frame retains the last sighting even at melee range");
        guide.Enter("", 0);
        guide.Enter("G1_1", 2);
        check(guide.Next(start, [camp], []) == spawn && guide.StaticTarget(spawn!) == new V(1314,305),
            "river: retry discards the previous fight position");
        guide.ObserveQuestStep("Another quest", enter);
        check(guide.Next(start, [camp], [alive with { HpCur = 0, HpMax = 0 }]) == spawn,
            "river: missing HP and another quest do not unlock town");
        guide.ObserveQuestStep(quest, enter);
        check(guide.Next(start, [camp], [alive]) == "e:58", "river: live boss beats a stale exit step");
        var dead = alive with { HpCur = 0, Grid = new(1263, 270) };
        check(guide.Next(start, [camp], [dead]) == "t:" + camp.Key && guide.ObjectiveKey == "river" &&
              guide.ObjectiveText == "Войти в Клирфелл", "river: confirmed kill switches to camp");
        guide.ObserveQuestStep(quest, kill);
        check(guide.Next(approach, [camp], []) == "t:" + camp.Key && guide.ObjectiveKey == "river",
            "river: stale tracker and proximity cannot reverse a kill or complete the transition");
        var resumed = new CampaignGuide(directory);
        resumed.SelectCharacter("River", "Test");
        resumed.Enter("G1_1", 2);
        check(resumed.Next(start, [camp], []) == "t:" + camp.Key, "river: restart after kill restores camp");
        resumed.SelectCharacter("Another", "Test");
        resumed.Enter("G1_1", 2);
        check(resumed.Next(start, [camp], []) == spawn, "river: no kill leakage across characters");
        resumed.ObserveQuestStep(quest, enter);
        check(resumed.Next(start, [camp], []) == "t:" + camp.Key, "river: tracker recovers a missed death");
        resumed.ObserveQuestStep(quest, kill);
        check(resumed.Next(start, [camp], []) == spawn, "river: active kill step cancels tracker-only exit");
    }
}
