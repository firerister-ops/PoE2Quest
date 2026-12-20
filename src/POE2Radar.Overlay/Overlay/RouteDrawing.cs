using POE2Radar.Core.Pathfinding;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using NumVec2 = System.Numerics.Vector2;
using GameVec2 = POE2Radar.Core.Game.Vector2;

namespace POE2Radar.Overlay;

/// <summary>One selected target's smoothed A* route: the selection-order color slot (0..7) used to pick
/// its draw/legend color and the smoothed grid-cell waypoints. Empty <see cref="Points"/> = no path.</summary>
public readonly record struct SelectedPath(int ColorSlot, IReadOnlyList<(int x, int y)> Points);

public sealed partial class OverlayRenderer
{
    internal int DrawnSegments { get; private set; }

    // Distinct, evenly-spread hues for per-landmark guidance paths / legend swatches.
    private static readonly Color4[] PathPalette =
    {
        new(0.20f, 0.90f, 0.40f, 1f), // green
        new(1.00f, 0.55f, 0.10f, 1f), // orange
        new(0.30f, 0.70f, 1.00f, 1f), // sky blue
        new(1.00f, 0.30f, 0.70f, 1f), // pink
        new(0.95f, 0.90f, 0.20f, 1f), // yellow
        new(0.60f, 0.40f, 1.00f, 1f), // violet
        new(0.20f, 1.00f, 0.85f, 1f), // teal
        new(1.00f, 0.40f, 0.40f, 1f), // salmon
    };

    /// <summary>The color a guidance path (and its legend swatch) draws in, by selection-order color slot.</summary>
    private static Color4 PathColor(int slot) => PathPalette[((slot % PathPalette.Length) + PathPalette.Length) % PathPalette.Length];

    /// <summary>
    /// Draw-only guidance routes rendered on the WORLD GROUND, shown when the big map is CLOSED.
    /// Each selected target's smoothed grid waypoints are converted to world space
    /// (grid × <see cref="GridConstants.GridToWorld"/>, at the player's world-Z plane) and projected
    /// via the camera WorldToScreen matrix — the same projection used for nameplates. Lines connect
    /// consecutive waypoints; a marker dot sits on each. Z is approximated by the player's height, so
    /// the line sits at the player's feet plane (it can float/sink on steep slopes — height TBD).
    /// </summary>
    private void DrawPathsWorld(ID2D1RenderTarget rt, RenderContext ctx)
    {
        if (ctx.CameraMatrix is not { } m || ctx.SelectedPaths.Count == 0) return;
        float W = ctx.WindowWidth, H = ctx.WindowHeight;

        // Ground plane height = the LIVE player feet Z (read this frame, not from the world-rate entity
        // list — the local player is filtered out of that). Paths sit at the player's feet.
        var z = ctx.PlayerWorld?.Z ?? 0f;

        // Project a ground-plane world point to screen; null when it's behind the camera.
        NumVec2? Proj(float wx, float wy)
        {
            var cw = wx * m[3] + wy * m[7] + z * m[11] + m[15];
            if (cw <= 0.0001f) return null;
            var cxp = wx * m[0] + wy * m[4] + z * m[8] + m[12];
            var cyp = wx * m[1] + wy * m[5] + z * m[9] + m[13];
            return new NumVec2((cxp / cw / 2f + 0.5f) * W, (0.5f - cyp / cw / 2f) * H);
        }

        // The line head is pinned to the player's LIVE world position every frame, so the first segment is
        // always (you → next waypoint) and tracks you smoothly between world-rate path updates.
        NumVec2? anchor = ctx.PlayerWorld is { } pw ? Proj(pw.X, pw.Y) : null;

        foreach (var path in ctx.SelectedPaths)
        {
            if (path.Points.Count == 0) continue;
            _bPath!.Color = PathColor(path.ColorSlot);

            NumVec2? prev = anchor;
            foreach (var (gx, gy) in path.Points)
            {
                float wx = gx * GridConstants.GridToWorld, wy = gy * GridConstants.GridToWorld;
                if (Proj(wx, wy) is not { } p) { prev = null; continue; } // waypoint behind camera — break the line
                if (prev is { } pr)
                {
                    rt.DrawLine(pr, p, _bPath, 3f);
                    DrawnSegments++;
                }
                rt.FillEllipse(new Ellipse(p, 4f, 4f), _bPath);
                prev = p;
            }
        }
    }

    /// <summary>
    /// Draw-only guidance routes. Each selected landmark gets its own smoothed walkable A* polyline
    /// (grid → screen), drawn in that landmark's legend color (<see cref="PathColor"/>). Routes are
    /// precomputed per-target by RadarApp; here we just project and stroke them.
    /// </summary>
    private void DrawPaths(ID2D1RenderTarget rt, RenderContext ctx, NumVec2 player, NumVec2 center, float scale)
    {
        foreach (var path in ctx.SelectedPaths)
        {
            if (path.Points.Count < 1) continue;
            _bPath!.Color = PathColor(path.ColorSlot);
            // Anchor the line head at the live player marker (center) so the route stays attached to the
            // player every frame, even between world-rate cursor updates / replans.
            NumVec2? prev = center;
            foreach (var (gx, gy) in path.Points)
            {
                var p = Project(new NumVec2(gx, gy), player, center, scale);
                if (prev is { } pr)
                {
                    rt.DrawLine(pr, p, _bPath, 2.4f);
                    DrawnSegments++;
                }
                prev = p;
            }
        }
    }

    private static NumVec2 Project(NumVec2 cell, NumVec2 player, NumVec2 center, float scale)
    {
        var d = cell - player;
        var md = MapProjection.GridDeltaToMapDelta(new GameVec2 { X = d.X, Y = d.Y }, scale);
        return new NumVec2(center.X + md.X, center.Y + md.Y);
    }
}
