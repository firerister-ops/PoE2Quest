using POE2Radar.Core.Game;
using V = System.Numerics.Vector2;

internal readonly record struct MovementSample(DateTimeOffset Utc, V Player, bool Dead = false);

// Retrospective evidence for one visit. A zero here means unsampled, not a measured wall.
internal sealed class MovementMask
{
    private readonly int _left, _top;
    public Poe2Live.TerrainData Sampled { get; }
    public Poe2Live.TerrainData Exact { get; }

    public (int x, int y) Local(V point) => ((int)point.X - _left, (int)point.Y - _top);

    public MovementMask(IReadOnlyList<MovementSample> track, IEnumerable<V> goals)
    {
        // Keep targets inside the grid even if the player never approached them.
        var points = track.Select(s => s.Player).Concat(goals).ToArray();
        _left = (int)points.Min(p => p.X) - 1;
        _top = (int)points.Min(p => p.Y) - 1;
        int w = (int)points.Max(p => p.X) - _left + 2;
        int h = (int)points.Max(p => p.Y) - _top + 2;
        Sampled = new(new byte[checked(w*h)], w, h);
        Exact = new(new byte[checked(w*h)], w, h);

        for (int i = 0; i < track.Count; i++)
        {
            var current = track[i];
            Mark(Sampled, Local(current.Player));
            Mark(Exact, Local(current.Player));
            if (i == 0) continue;
            var previous = track[i-1];
            if (previous.Dead || current.Dead || current.Utc < previous.Utc ||
                current.Utc - previous.Utc > TimeSpan.FromMilliseconds(250) ||
                V.DistanceSquared(previous.Player, current.Player) > 36) continue;

            // Baseline from the first route audit. Fixed subdivisions can miss a short cell crossing.
            for (int j = 1; j < 12; j++)
                Mark(Sampled, Local(V.Lerp(previous.Player, current.Player, j/12f)));
            Trace(previous.Player, current.Player);
        }
    }

    private static void Mark(Poe2Live.TerrainData map, (int x, int y) p) =>
        map.Walkable[p.y * map.Width + p.x] = 1;

    private void Trace(V a, V b)
    {
        int x = (int)a.X, y = (int)a.Y;
        double dx = (double)b.X - a.X, dy = (double)b.Y - a.Y;
        int sx = Math.Sign(dx), sy = Math.Sign(dy);
        while (x != (int)b.X || y != (int)b.Y)
        {
            double tx = x == (int)b.X ? double.PositiveInfinity : (x + (sx > 0 ? 1 : 0) - (double)a.X) / dx;
            double ty = y == (int)b.Y ? double.PositiveInfinity : (y + (sy > 0 ? 1 : 0) - (double)a.Y) / dy;
            // A corner touch supplies no evidence for either side cell.
            if (tx <= ty) x += sx;
            if (ty <= tx) y += sy;
            Mark(Exact, (x - _left, y - _top));
        }
    }
}
