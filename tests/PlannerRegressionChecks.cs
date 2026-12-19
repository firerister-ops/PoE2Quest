using POE2Radar.Core.Game;
using POE2Radar.Core.Pathfinding;
using POE2Radar.Overlay.Navigation;
using V = System.Numerics.Vector2;

internal static class PlannerRegressionChecks
{
    public static void Run(Action<bool,string> check)
    {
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
