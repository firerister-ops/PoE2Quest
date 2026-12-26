using POE2Radar.Core.Pathfinding;
using Vortice.Direct2D1;
using Vec = System.Numerics.Vector2;
using GameVec2 = POE2Radar.Core.Game.Vector2;

namespace POE2Radar.Overlay;

public sealed partial class OverlayRenderer
{
    internal int DrawnSegments { get; private set; }
    internal int CornerSegments { get; private set; }

    private void DrawCorner(ID2D1RenderTarget rt, RenderContext ctx, Vec player, POE2Radar.Core.Game.Poe2Live.CornerMap map)
    {
        var center = new Vec(map.X + map.Width / 2, map.Y + map.Height / 2);
        var scale = map.Zoom * (_window.Height / 677f);
        var previous = center;
        rt.PushAxisAlignedClip(new Vortice.RawRectF(map.X, map.Y, map.X + map.Width, map.Y + map.Height),
            AntialiasMode.Aliased);
        try
        {
            foreach (var (x,y) in ctx.Points)
            {
                var p = Project(new Vec(x,y), player, center, scale);
                if (MathF.Max(previous.X,p.X) >= map.X && MathF.Min(previous.X,p.X) <= map.X + map.Width &&
                    MathF.Max(previous.Y,p.Y) >= map.Y && MathF.Min(previous.Y,p.Y) <= map.Y + map.Height)
                {
                    rt.DrawLine(previous, p, _caption, 3f * ctx.LineSize);
                    rt.DrawLine(previous, p, _gold, 1.5f * ctx.LineSize);
                    CornerSegments++;
                }
                previous = p;
            }
        }
        finally { rt.PopAxisAlignedClip(); }
    }
    internal Vec? CompassDirection { get; private set; }

    private void Line(ID2D1RenderTarget rt, Vec from, Vec to, float size)
    {
        rt.DrawLine(from, to, _caption, 4.4f * size);
        rt.DrawLine(from, to, _gold, 2.6f * size);
        rt.DrawLine(from, to, _text, 1.1f * size);
        DrawnSegments++;
    }

    private void Compass(Vec origin, Vec delta, float size)
    {
        var direction = Vec.Normalize(delta);
        CompassDirection = direction;
        _art.Pointer(origin + direction * (87 * size), direction, size, true);
        DrawnSegments++;
    }

    private void Trail(Vec from, Vec to, float size, ref float offset)
    {
        float length = Vec.Distance(from, to);
        if (length < .01f) return;
        var direction = (to - from) / length;
        float step = 64 * size;
        // Bound work even for segments projected near the camera plane.
        float radius = MathF.Sqrt(_window.Width * _window.Width + _window.Height * _window.Height) * .5f + 32;
        var screen = new Vec(_window.Width / 2f, _window.Height / 2f);
        float closest = Vec.Dot(screen - from, direction);
        float start = MathF.Max(0, closest - radius);
        float end = MathF.Min(length, closest + radius);
        float next = offset + MathF.Max(0, MathF.Ceiling((start - offset) / step)) * step;
        for (int i = 0; i <= 2*radius/step && next < end; i++, next += step)
        {
            var p = from + direction * next;
            if (p.X < -16 || p.X > _window.Width+16 || p.Y < -16 || p.Y > _window.Height+16) continue;
            _art.Pointer(p, direction, size, false);
            DrawnSegments++;
        }
        offset = ((offset - length) % step + step) % step;
    }

    private void DrawPathsWorld(ID2D1RenderTarget rt, RenderContext ctx, Vec grid, Vec? compassTarget)
    {
        if (ctx.CameraMatrix is not { } m || ctx.PlayerWorld is not { } player) return;
        Vec? ProjectGround(float x, float y)
        {
            float w = x*m[3] + y*m[7] + player.Z*m[11] + m[15];
            if (w <= .0001f) return null;
            float px = (x*m[0] + y*m[4] + player.Z*m[8] + m[12]) / w;
            float py = (x*m[1] + y*m[5] + player.Z*m[9] + m[13]) / w;
            if (!float.IsFinite(px) || !float.IsFinite(py)) return null;
            return new Vec((px+1)*.5f*_window.Width, (1-py)*.5f*_window.Height);
        }

        if (ProjectGround(player.X, player.Y) is not { } origin) return;
        if (ctx.Mode == NavigationMode.Compass)
        {
            if (compassTarget is not { } target || target == grid) return;
            // Project a short ray so a distant goal behind the camera plane still has a bearing.
            var ray = Vec.Normalize(target - grid) * GridConstants.GridToWorld;
            if (ProjectGround(player.X + ray.X, player.Y + ray.Y) is { } tip && tip != origin)
                Compass(origin, tip - origin, ctx.CompassSize);
            if (ProjectGround(target.X * GridConstants.GridToWorld, target.Y * GridConstants.GridToWorld) is { } dest)
                Destination(dest, ctx);
            return;
        }
        if (ctx.Points.Count == 0) return;
        Vec? previous = origin;
        float offset = 21 * ctx.LineSize;
        for (int i = 0; i < ctx.Points.Count; i++)
        {
            var (gx, gy) = ctx.Points[i];
            var projected = ProjectGround(gx * GridConstants.GridToWorld, gy * GridConstants.GridToWorld);
            if (projected is { } p && previous is { } from)
            {
                if (ctx.Mode == NavigationMode.Trail)
                    Trail(from, p, ctx.LineSize, ref offset);
                else
                {
                    Line(rt, from, p, ctx.LineSize);
                    if (i > 0 && Vec.DistanceSquared(from, p) > 1600) _art.Diamond(from, 5*ctx.LineSize);
                }
            }
            previous = projected;
        }
        if (previous is { } end) Destination(end, ctx);
    }

    private void Destination(Vec p, RenderContext ctx)
    {
        if (p.X < 0 || p.X > _window.Width || p.Y < 0 || p.Y > _window.Height) return;
        _art.Icon(ctx.Icon, p - new Vec(0, 18*ctx.IconSize), 31*ctx.IconSize);
    }

    private void DrawPaths(ID2D1RenderTarget rt, RenderContext ctx, Vec player, Vec center, float scale, Vec? marker)
    {
        Vec previous = center;
        for (int i = 0; i < ctx.Points.Count; i++)
        {
            var (gx, gy) = ctx.Points[i];
            var p = Project(new Vec(gx, gy), player, center, scale);
            Line(rt, previous, p, ctx.LineSize);
            if (i > 0 && Vec.DistanceSquared(previous, p) > 1600) _art.Diamond(previous, 4*ctx.LineSize);
            previous = p;
        }
        if (marker is { } target) Destination(Project(target, player, center, scale), ctx);
        else if (ctx.Points.Count > 0) Destination(previous, ctx);
    }

    private static Vec Project(Vec cell, Vec player, Vec center, float scale)
    {
        var d = cell - player;
        var md = MapProjection.GridDeltaToMapDelta(new GameVec2 { X = d.X, Y = d.Y }, scale);
        return new Vec(center.X + md.X, center.Y + md.Y);
    }
}
