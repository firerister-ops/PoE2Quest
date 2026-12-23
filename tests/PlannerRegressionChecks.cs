using POE2Radar.Core.Game;
using POE2Radar.Core.Pathfinding;
using POE2Radar.Overlay.Navigation;
using V = System.Numerics.Vector2;

internal static class PlannerRegressionChecks
{
    public static void Run(Action<bool,string> check)
    {
        var disconnected = new byte[100 * 100];
        disconnected[101] = 1;
        var sample = new Poe2Live.TerrainData(disconnected, 100, 100);
        var probe = new PathPlanner();
        probe.Plan(sample, (1, 1), (80, 80));
        check(probe.LastFailure == "blocked-goal-window", "no walkable cells near the target");
        disconnected[8081] = 1;
        probe.Plan(sample, (1, 1), (80, 80));
        check(probe.LastFailure == "disconnected-goal-window", "approach cells are unreachable");
        disconnected[8080] = 1;
        probe.Plan(sample, (1, 1), (80, 80));
        check(probe.LastFailure == "disconnected-goal", "walkable goal is isolated");
        Array.Fill(disconnected, (byte)1);
        probe.Plan(sample, (1, 1), (80, 80), maxNodes: 1);
        check(probe.LastFailure == "node-budget", "search budget exhaustion distinguished from disconnection");
        probe.Plan(sample, (1, 1), (80, 80));
        check(probe.LastFailure == null, "successful plan clears prior reason");

        // A long detour used to exhaust more queue entries than the entire
        // grid has cells, even when the goal was reachable (Hunting Grounds).
        for (int y = 0; y < 99; y++) disconnected[y * 100 + 50] = 0;
        var detour = probe.Plan(sample, (1, 1), (80, 1), maxNodes: disconnected.Length);
        check(detour.Count > 0 && detour[^1] == (80, 1) && detour.Any(p => p.y == 99),
            "detour around a wall fits the unique cell budget");
        disconnected[9950] = 0;
        probe.Plan(sample, (1, 1), (80, 1), maxNodes: disconnected.Length);
        check(probe.LastFailure == "disconnected-goal", "duplicate queue entries cannot hide a sealed wall");
        disconnected[9950] = 1;
        check(probe.Plan(sample, (80, 1), (1, 1), maxNodes: disconnected.Length).Count > 0,
            "a later plan can revisit every cell of the previous search");

        var grid = new byte[80*80];
        var terrain = new Poe2Live.TerrainData(grid,80,80);
        var planner = new PathPlanner();
        var reader = new TerrainCellReader(terrain);
        Array.Fill(grid,(byte)1);
        Array.Clear(grid,40*80,80);
        var path = planner.Plan(terrain,(50,60),(50,40));
        check(path.Count > 0 && path[^1].y == 41, "planner reaches accessible side of blocked goal");
        Array.Clear(grid);
        grid[10*80+10] = grid[11*80+11] = 1;
        check(planner.Plan(terrain,(10,10),(11,11)).Count == 0, "planner cannot cross blocked diagonal");
        check(!PathSmoother.HasLineOfSight(reader,10,10,11,11), "smoothing cannot cross blocked diagonal");
        Array.Clear(grid);
        for (int i=10;i<=45;i++) { grid[10*80+i]=1; grid[i*80+12]=1; }
        path = planner.Plan(terrain,(10,10),(12,45));
        var track = new RouteTracker();
        track.ApplyResult(path,new V(12,45));
        track.Maintain(new V(10,10),reader);
        check(track.CurrentPoints.Count > 0 &&
            PathSmoother.HasLineOfSight(reader,10,10,track.CurrentPoints[0].x,track.CurrentPoints[0].y),
            "tracker preserves visible first turn");
        track.Maintain(new V(11,10),reader);
        check(track.CurrentPoints.Count > 0 &&
            PathSmoother.HasLineOfSight(reader,11,10,track.CurrentPoints[0].x,track.CurrentPoints[0].y),
            "tracker preserves visible first segment after movement");
        grid[12*80+35] = 1;
        track.Maintain(new V(35,12),reader);
        check(track.CurrentPoints.Count == 0, "tracker drops a path whose head crosses a wall");
        track.ApplyResult([(12,20),(12,45)],new V(12,45));
        track.Maintain(new V(35,10),reader);
        check(track.CurrentPoints.SequenceEqual(new (int,int)[]{(12,10),(12,20),(12,45)}),
            "repair turns around the corner and keeps the original suffix");
        track.ApplyResult([(12,20),(12,10),(10,10)],new V(10,10));
        track.Maintain(new V(35,10),reader);
        check(track.CurrentPoints.SequenceEqual(new (int,int)[]{(12,10),(10,10)}),
            "rejoin the first visible waypoint without a wall crossing");
        Array.Fill(grid, (byte)1);
        grid[11*80+10] = 0;
        check(PathSmoother.HasLineOfSight(reader,10,10,14,11), "shallow rays ignore cells outside the supercover");
        Array.Clear(grid);
        for (int i=0; i<80; i++) grid[50*80+i]=1;
        grid[41*80+41]=1;
        path = planner.Plan(terrain, (5,50), (41,42));
        check(path.Count > 1 && path[^1] == (41,50), "skip closest isolated island in favor of a reachable cell");
    }
}
