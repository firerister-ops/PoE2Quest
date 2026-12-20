using POE2Radar.Core.Game;
using POE2Radar.Core.Pathfinding;
using POE2Radar.Overlay;
using V = System.Numerics.Vector2;

internal static class RiverbankChecks
{
    internal static void Run(Action<bool, string> check)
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
        var guide = new CampaignGuide();
        guide.Enter("G1_1", 1);
        check(guide.Next(approach, [camp], []) == "t:" + camp.Key && guide.ObjectiveKey == "river",
            "river: reaching the approach never completes the transition");
    }
}
