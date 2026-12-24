using POE2Radar.Core.Game;

namespace POE2Radar.Core.Pathfinding;

public readonly record struct CheckpointShortcut(CampaignCheckpoint From, CampaignCheckpoint To);

/// <summary>Compare the drawn walk with one local warp between points reached in this instance.</summary>
public static class CheckpointPath
{
    // Budget one warp as four seconds at the observed campaign pace of about 30 grid cells/s.
    private const float WarpCost = 120;

    public static (IReadOnlyList<(int x, int y)> Path, CheckpointShortcut? Shortcut, string? Failure) Plan(
        PathPlanner planner, Poe2Live.TerrainData terrain, (int x, int y) start, (int x, int y) goal,
        IReadOnlyList<CampaignCheckpoint>? points, bool prisonApproach = false, int tileRadius = 0)
    {
        var direct = planner.Plan(terrain, start, goal, allowPartial: prisonApproach, tileRadius: tileRadius);
        string? failure = planner.LastFailure;
        float best = Length(direct);
        if (points is null || points.Count < 2 || best <= WarpCost) return (direct, null, failure);

        var suffixes = new List<(CampaignCheckpoint Point, float Cost)>();
        foreach (var point in points)
        {
            var arrival = (point.ApproachX, point.ApproachY);
            if (Distance(arrival, goal) + WarpCost >= best) continue;
            var suffix = planner.Plan(terrain, arrival, goal, tileRadius: tileRadius);
            float cost = Length(suffix);
            if (cost + WarpCost < best) suffixes.Add((point, cost));
        }
        if (suffixes.Count == 0) return (direct, null, failure);

        CheckpointShortcut? shortcut = null;
        IReadOnlyList<(int x, int y)> firstLeg = direct;
        suffixes.Sort((a, b) => a.Cost.CompareTo(b.Cost));
        foreach (var from in points)
        {
            // A waypoint itself opens the world menu. A local checkpoint can warp to it.
            if (from.IsWaypoint) continue;
            var approach = (from.ApproachX, from.ApproachY);
            var suffixIndex = suffixes.FindIndex(s => s.Point.Id != from.Id);
            if (suffixIndex < 0) continue;
            var destination = suffixes[suffixIndex];
            if (Distance(start, approach) + WarpCost + destination.Cost >= best) continue;
            var prefix = planner.Plan(terrain, start, approach);
            float cost = Length(prefix) + WarpCost + destination.Cost;
            if (cost >= best) continue;
            best = cost;
            firstLeg = prefix;
            shortcut = new(from, destination.Point);
        }
        return (firstLeg, shortcut, shortcut == null ? failure : null);
    }

    private static float Distance((int x, int y) a, (int x, int y) b)
    {
        float dx = a.x - b.x, dy = a.y - b.y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static float Length(IReadOnlyList<(int x, int y)> path)
    {
        if (path.Count == 0) return float.PositiveInfinity;
        float length = 0;
        for (int i = 1; i < path.Count; i++) length += Distance(path[i - 1], path[i]);
        return length;
    }
}
