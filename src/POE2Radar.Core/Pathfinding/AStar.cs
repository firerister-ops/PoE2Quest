namespace POE2Radar.Core.Pathfinding;

/// <summary>One cell on a path — just a grid coordinate. This is a draw-only path
/// (rendered as a guidance line); it never drives movement, and PoE2 has no gap
/// closers, so there is no per-step action.</summary>
public readonly record struct PathCell(int X, int Y);

public readonly record struct Path(bool Found, float Cost, IReadOnlyList<PathCell> Cells)
{
    public static readonly Path NoPath = new(false, 0f, Array.Empty<PathCell>());
}

/// <summary>
/// Walk-only A* pathfinder over a grid exposed via <see cref="ICellReader"/>. Per-instance
/// buffers are kept and reused via a generation stamp — no per-call buffer alloc.
///
/// <para>Cost model: walking onto a cell with value v costs <c>(6 - v) × stepDistance</c>
/// when <c>flatCost</c> is false (weighted terrain), or just <c>stepDistance</c> when
/// <c>flatCost</c> is true (binary grids where every walkable cell is equal). Diagonal
/// steps cost √2 × the cardinal cost.</para>
/// </summary>
public sealed class AStar
{
    // 8-neighbor offsets: (dx, dy, baseStepCost). Stack-friendly fixed-size data.
    private static readonly (int dx, int dy, float cost)[] Neighbors =
    {
        ( 1,  0, 1f),
        (-1,  0, 1f),
        ( 0,  1, 1f),
        ( 0, -1, 1f),
        ( 1,  1, 1.4142136f),
        ( 1, -1, 1.4142136f),
        (-1,  1, 1.4142136f),
        (-1, -1, 1.4142136f),
    };

    private readonly int _width;
    private readonly int _height;
    private readonly float[] _gScore;
    private readonly int[]   _cameFrom;
    private readonly int[]   _generation;
    private int _currentGen;

    internal string? LastFailure { get; private set; }

    private Path Failed(string reason)
    {
        LastFailure = reason;
        return Path.NoPath;
    }

    public int Width  => _width;
    public int Height => _height;

    public AStar(int width, int height)
    {
        _width  = width;
        _height = height;
        var n = width * height;
        _gScore     = new float[n];
        _cameFrom   = new int[n];
        _generation = new int[n];
    }

    /// <summary>
    /// Pathfind from <paramref name="start"/> to <paramref name="goal"/>. A blocked destination uses the closest reachable
    /// cell found in the 32-cell search window within the node budget.
    /// </summary>
    public Path FindPath(
        ICellReader pf, PathCell start, PathCell goal,
        int maxNodes = 200_000, bool flatCost = false, bool allowPartial = false, int tileRadius = 0)
    {
        LastFailure = null;
        if (pf.Width != _width || pf.Height != _height)
            throw new ArgumentException($"Reader dims {pf.Width}x{pf.Height} != A* dims {_width}x{_height}");

        var (sx, sy) = (Math.Clamp(start.X, 0, _width - 1), Math.Clamp(start.Y, 0, _height - 1));
        var (gx, gy) = (Math.Clamp(goal .X, 0, _width - 1), Math.Clamp(goal .Y, 0, _height - 1));

        if (pf.Read(sx, sy) == 0) (sx, sy) = SnapToWalkable(pf, sx, sy);
        bool blockedGoal = pf.Read(gx, gy) == 0;
        if (pf.Read(sx, sy) == 0) return Failed("blocked-start");

        int minimumDistance = int.MaxValue;
        // A blocked landmark can be farther than 32 cells from the path.
        // Bound the approach search before expanding the entire reachable area.
        int radius = Math.Max(32, tileRadius);
        if (blockedGoal)
            for (int y = Math.Max(0, gy-radius); y <= Math.Min(_height-1, gy+radius); y++)
                for (int x = Math.Max(0, gx-radius); x <= Math.Min(_width-1, gx+radius); x++)
                    if (pf.Read(x,y) != 0)
                        minimumDistance = Math.Min(minimumDistance, (x-gx)*(x-gx)+(y-gy)*(y-gy));
        if (minimumDistance == int.MaxValue && blockedGoal && !allowPartial) return Failed("blocked-goal-window");

        // A positive stamp is open, its negative is closed for this search.
        if (_currentGen == int.MaxValue) { Array.Clear(_generation); _currentGen = 0; }
        _currentGen++;

        var open = new PriorityQueue<int, float>();
        var startIdx = sy * _width + sx;
        var goalIdx  = gy * _width + gx;

        _gScore    [startIdx] = 0f;
        _cameFrom  [startIdx] = -1;
        _generation[startIdx] = _currentGen;
        open.Enqueue(startIdx, Heuristic(sx, sy, gx, gy));

        var bestIdx = -1; var bestDistance = int.MaxValue;
        var expanded = 0;
        while (open.TryDequeue(out var currentIdx, out _))
        {
            // Improving a cell enqueues it again. Its older queue entries must
            // neither expand the same neighbours nor consume the node budget.
            if (_generation[currentIdx] == -_currentGen) continue;
            if (expanded >= maxNodes)
                return bestIdx >= 0 ? ReconstructPath(bestIdx, _gScore[bestIdx]) : Failed("node-budget");
            expanded++;
            _generation[currentIdx] = -_currentGen;

            if (!blockedGoal && currentIdx == goalIdx)
                return ReconstructPath(currentIdx, _gScore[currentIdx]);

            var cx = currentIdx % _width;
            var cy = currentIdx / _width;
            var currentG = _gScore[currentIdx];
            // A closed door can separate a walkable target from the current room.
            // Only callers requesting an approach may use the nearest reachable cell.
            if (allowPartial || ((blockedGoal || tileRadius > 0) && Math.Abs(cx-gx) <= radius && Math.Abs(cy-gy) <= radius))
            {
                int dist = (cx-gx)*(cx-gx)+(cy-gy)*(cy-gy);
                if (dist < bestDistance) { bestDistance = dist; bestIdx = currentIdx; }
                if (bestDistance == minimumDistance) return ReconstructPath(bestIdx, _gScore[bestIdx]);
            }

            foreach (var (dx, dy, baseCost) in Neighbors)
            {
                var nx = cx + dx;
                var ny = cy + dy;
                if ((uint)nx >= (uint)_width || (uint)ny >= (uint)_height) continue;

                var nIdx = ny * _width + nx;
                if (_generation[nIdx] == -_currentGen) continue;

                var cellValue = pf.Read(nx, ny);
                if (cellValue == 0) continue;
                if (dx != 0 && dy != 0 && (pf.Read(cx + dx, cy) == 0 || pf.Read(cx, cy + dy) == 0)) continue;

                var stepCost  = flatCost ? baseCost : baseCost * (6 - cellValue);
                var tentative = currentG + stepCost;

                var seen = _generation[nIdx] == _currentGen;
                if (seen && tentative >= _gScore[nIdx]) continue;

                _gScore    [nIdx] = tentative;
                _cameFrom  [nIdx] = currentIdx;
                _generation[nIdx] = _currentGen;
                open.Enqueue(nIdx, tentative + Heuristic(nx, ny, gx, gy));
            }
        }

        if (bestIdx >= 0) return ReconstructPath(bestIdx, _gScore[bestIdx]);
        return Failed(blockedGoal ? "disconnected-goal-window" : "disconnected-goal");
    }

    /// <summary>
    /// Octile distance with a tiny inflation. The pure octile heuristic is admissible (never
    /// overestimates) but produces enormous fans of equal-cost cells in open terrain — A*
    /// expands all of them. Multiplying by ~1.001 breaks the ties without meaningfully
    /// affecting path optimality (worst case 0.1 % longer than optimal) and dramatically cuts
    /// node count in long-distance searches. Standard "weighted A*" trick.
    /// </summary>
    private static float Heuristic(int x, int y, int gx, int gy)
    {
        var dx = Math.Abs(x - gx);
        var dy = Math.Abs(y - gy);
        var octile = (dx + dy) + (1.4142136f - 2f) * Math.Min(dx, dy);
        return octile * 1.001f;
    }

    private Path ReconstructPath(int goalIdx, float cost)
    {
        var cells = new List<PathCell>();
        var idx = goalIdx;
        while (idx != -1)
        {
            cells.Add(new PathCell(idx % _width, idx / _width));
            idx = _cameFrom[idx];
        }
        cells.Reverse();
        return new Path(true, cost, cells);
    }

    private (int x, int y) SnapToWalkable(ICellReader pf, int x, int y, int maxRadius = 32)
    {
        for (var r = 1; r <= maxRadius; r++)
        {
            for (var dy = -r; dy <= r; dy++)
            {
                for (var dx = -r; dx <= r; dx++)
                {
                    if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                    var nx = x + dx;
                    var ny = y + dy;
                    if ((uint)nx >= (uint)_width || (uint)ny >= (uint)_height) continue;
                    if (pf.Read(nx, ny) > 0) return (nx, ny);
                }
            }
        }
        return (x, y);
    }
}
