using POE2Radar.Core.Game;
using POE2Radar.Core.Pathfinding;
using POE2Radar.Overlay.Navigation;

internal readonly record struct RouteCheck(string Status, int Nodes = 0, int? X = null, int? Y = null)
{
    public bool HasLine => Status is "exact" or "approach";

    public static RouteCheck Plan(PathPlanner planner, Poe2Live.TerrainData grid,
        (int x, int y) start, (int x, int y) goal)
    {
        bool Inside((int x, int y) p) => (uint)p.x < grid.Width && (uint)p.y < grid.Height;
        if (!Inside(start) || !Inside(goal)) return new("outside");
        var cells = new TerrainCellReader(grid);
        if (cells.Read(start.x, start.y) == 0) return new("blocked-start");
        var path = planner.Plan(grid, start, goal);
        if (path.Count == 0) return new("no-path");

        var tracker = new RouteTracker();
        tracker.ApplyResult(path, new(goal.x, goal.y));
        tracker.Maintain(new(start.x, start.y), cells);
        if (tracker.CurrentPoints.Count == 0) return new("dropped", path.Count);
        var previous = start;
        foreach (var next in tracker.CurrentPoints)
        {
            if (!PathSmoother.HasLineOfSight(cells, previous.x, previous.y, next.x, next.y))
                throw new InvalidOperationException($"Obstructed segment {previous} to {next}");
            previous = next;
        }
        string status = previous == start ? "stationary" : previous == goal ? "exact" : "approach";
        return new(status, path.Count, previous.x, previous.y);
    }
}
