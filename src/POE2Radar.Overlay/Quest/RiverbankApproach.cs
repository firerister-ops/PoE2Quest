using POE2Radar.Core.Game;
using V = System.Numerics.Vector2;

namespace POE2Radar.Overlay;

// The Riverbank camp is a single landmark made of many tiles. Its average
// can land deep inside scenery. Only the automatic river leg uses this point.
internal sealed class RiverbankApproach
{
    private Poe2Live.TerrainData? _terrain;
    private string? _id;
    private V _point;

    public V Resolve(Poe2Live.Landmark mark, Poe2Live.TerrainData grid, V player)
    {
        if (mark.RiverTiles is not { Count: > 0 } tiles || player == V.Zero) return mark.Center;
        if (ReferenceEquals(grid, _terrain) && _id == mark.Key) return _point;

        var (w, h) = (grid.Width, grid.Height);
        int sx = (int)player.X, sy = (int)player.Y;
        if ((uint)sx >= w || (uint)sy >= h || grid.Walkable[sy * w + sx] == 0) return mark.Center;

        // Cardinal connectivity is sufficient. Every allowed diagonal already
        // has a walkable side cell. Do this once per visit, never on every tick.
        var seen = new bool[grid.Walkable.Length];
        var pending = new Queue<int>();
        void Visit(int cell)
        {
            if (seen[cell] || grid.Walkable[cell] == 0) return;
            seen[cell] = true;
            pending.Enqueue(cell);
        }

        Visit(sy * w + sx);
        while (pending.TryDequeue(out var i))
        {
            int x = i % w;
            if (x != 0) Visit(i - 1);
            if (x + 1 < w) Visit(i + 1);
            if (i >= w) Visit(i - w);
            if (i + w < seen.Length) Visit(i + w);
        }

        _terrain = grid;
        _id = mark.Key;
        _point = mark.Center;
        int cx = (int)mark.Center.X, cy = (int)mark.Center.Y;
        if ((uint)cx < w && (uint)cy < h && seen[cy * w + cx]) return _point;

        float best = float.PositiveInfinity;
        const int size = Poe2.Terrain.TileGridCells;
        foreach (var (tx, ty) in tiles)
        for (int y = ty * size; y < (ty + 1) * size && y < h; y++)
        for (int x = tx * size; x < (tx + 1) * size && x < w; x++)
        {
            if (!seen[y * w + x]) continue;
            var candidate = new V(x, y);
            float distance = V.DistanceSquared(mark.Center, candidate);
            if (distance >= best) continue;
            best = distance;
            _point = candidate;
        }
        // Without evidence of an approach leave the original planner result intact.
        return _point;
    }
}
