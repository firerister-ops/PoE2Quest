using System.Numerics;
using POE2Radar.Core.Game;
using POE2Radar.Core.Pathfinding;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using Vec = System.Numerics.Vector2;

namespace POE2Radar.Overlay;

internal readonly record struct RenderContext(POE2Radar.Core.Game.Vector3? PlayerWorld, float[]? CameraMatrix,
    IReadOnlyList<(int x, int y)> Points, NavigationMode Mode, float Size, QuestIcon Icon);

public sealed partial class OverlayRenderer : IDisposable
{
    private readonly OverlayWindow _window;
    private readonly ID2D1SolidColorBrush _text, _gold, _caption;
    private readonly QuestArt _art;
    private IDWriteTextLayout? _objectiveLayout;
    private string? _objectiveText;
    private float _objectiveWidth;
    private readonly IDWriteTextFormat _font;
    private readonly TerrainBitmap _terrain;
    private bool _visible;

    public OverlayRenderer(OverlayWindow window)
    {
        _window = window;
        var rt = window.RenderTarget;
        _art = new QuestArt(rt);
        _text = rt.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));
        _gold = rt.CreateSolidColorBrush(new Color4(1f, 0.79f, 0.32f, 1));
        _caption = rt.CreateSolidColorBrush(new Color4(0.08f, 0.06f, 0.04f, 1));
        _font = window.DWriteFactory.CreateTextFormat("Segoe UI", null, FontWeight.SemiBold,
            FontStyle.Normal, FontStretch.Normal, 13f, "ru-ru");
        _terrain = new TerrainBitmap(rt);
    }

    public void Clear()
    {
        if (!_visible) return;
        var rt = _window.RenderTarget;
        rt.BeginDraw();
        rt.Clear(OverlayWindow.ChromaKey);
        rt.EndDraw();
        _window.Present();
        _visible = false;
    }

    internal static (Vec Tip, Vec Tail, float CaptionTop) TravelArrow(Poe2Live.TravelHighlight target, long milliseconds)
    {
        bool above = target.TopLeft.Y >= 60;
        float direction = above ? -1 : 1;
        float edge = target.TopLeft.Y + (above ? 0 : target.Size.Y);
        float gap = 10 - 3 * MathF.Cos(MathF.Tau * (milliseconds % 1000) / 1000f);
        var tip = new Vec(target.TopLeft.X + target.Size.X / 2, edge + direction * gap);
        return (tip, tip + new Vec(0, direction * 16), edge + (above ? -58 : 35));
    }

    public void Draw(Vec player, Poe2Live.MapUi map, uint hash, Poe2Live.TerrainData? terrain,
        IReadOnlyList<Poe2Live.Landmark> marks, IReadOnlyList<(int x, int y)> points,
        POE2Radar.Core.Game.Vector3? world, float[]? camera, Poe2Live.TravelHighlight? highlight = null,
        string? hint = null, string? objective = null, float? experienceBarTop = null,
        CheckpointShortcut? checkpoint = null, string? itemHint = null, IReadOnlyList<CampaignSearchArea>? searches = null,
        NavigationMode navigation = NavigationMode.Compass, int navigationSize = 100,
        string? objectiveKey = null, Vec? compassTarget = null)
    {
        DrawnSegments = 0;
        CornerSegments = 0;
        float size = Math.Clamp(navigationSize, 50, 150) / 100f;
        var icon = checkpoint != null && (map.IsVisible || navigation != NavigationMode.Compass)
            ? QuestIcon.Checkpoint : QuestIcons.Resolve(objectiveKey, objective);
        var ctx = new RenderContext(world, camera, points, navigation, size, icon);
        CompassDirection = null;
        var rt = _window.RenderTarget;
        rt.BeginDraw();
        rt.Clear(OverlayWindow.ChromaKey);
        rt.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Grayscale;
        try
        {
            if (map.IsVisible)
            {
                var center = new Vec(_window.Width * .5f + map.ShiftX, _window.Height * .5f + map.ShiftY - 20);
                var scale = map.Zoom * (_window.Height / 677f);
                if (terrain is not null)
                {
                    _terrain.EnsureBuiltRaw(terrain.Walkable, terrain.Width, terrain.Height, hash,
                        false, new TerrainBitmap.TerrainStyle(130,100,80,30,255,220,60,180));
                    if (_terrain.Bitmap is { } bitmap)
                    {
                        var origin = Project(Vec.Zero, player, center, scale);
                        var x = (Project(new Vec(terrain.Width, 0), player, center, scale) - origin) / terrain.Width;
                        var y = (Project(new Vec(0, terrain.Height), player, center, scale) - origin) / terrain.Height;
                        var previous = rt.Transform;
                        rt.Transform = new Matrix3x2(x.X, x.Y, y.X, y.Y, origin.X, origin.Y);
                        try { rt.DrawBitmap(bitmap, 1f, BitmapInterpolationMode.Linear, new Rect(0,0,terrain.Width,terrain.Height)); }
                        finally { rt.Transform = previous; }
                    }
                }
                foreach (var mark in marks)
                {
                    var p = Project(mark.Center, player, center, scale);
                    if (p.X < -270 || p.Y < -16 || p.X > _window.Width+16 || p.Y > _window.Height+16) continue;
                    var name = mark.CuratedName ?? mark.Name;
                    _art.Icon(QuestIcons.Resolve(null, name), p, 16*size);
                    rt.DrawText(name, _font, new Rect(p.X+10*size,p.Y-9,250,20),
                        _text, DrawTextOptions.Clip);
                }
                if (searches != null)
                    foreach (var search in searches)
                    {
                        var p = Project(search.Center, player, center, scale);
                        // Project the whole grid circle, including the map's foreshortened axis.
                        Vec Edge(int i)
                        {
                            float angle = i * MathF.Tau / 64;
                            var delta = search.Radius * new Vec(MathF.Cos(angle), MathF.Sin(angle));
                            return Project(search.Center + delta, player, center, scale);
                        }
                        for (int i = 0; i < 64; i += 2) rt.DrawLine(Edge(i), Edge(i + 1), _gold, 2f);
                        _art.Icon(QuestIcon.Search, p - new Vec(0, 22*size), 22*size);
                        using var label = _window.DWriteFactory.CreateTextLayout(search.Label, _font, _window.Width, 24);
                        rt.DrawTextLayout(p - new Vec(label.Metrics.Width / 2, label.Metrics.Height / 2), label, _gold);
                    }
                DrawPaths(rt, ctx, player, center, scale);
                if (highlight == null && checkpoint is { } warp &&
                    Vec.DistanceSquared(player, new(warp.From.X, warp.From.Y)) <= 23 * 23)
                    highlight = CheckpointHighlight(warp.To, player, center, scale, _window.Width, _window.Height);
            }
            else
            {
                DrawPathsWorld(rt, ctx, player, compassTarget);
                if (map.Corner is { } corner && points.Count > 0) DrawCorner(rt, ctx, player, corner);
            }

            float hintTop = 32;
            if (hint != null) hintTop = DrawHint(hint, hintTop);
            if (itemHint != null && itemHint != hint) DrawHint(itemHint, hintTop);
            if (highlight is { } h)
            {
                var p = h.TopLeft;
                rt.DrawRectangle(new Rect(p.X-3, p.Y-3, h.Size.X+6, h.Size.Y+6), _gold, 2f);
                using var layout = _window.DWriteFactory.CreateTextLayout(h.Label, _font, _window.Width, 24);
                float width = Math.Min(_window.Width, MathF.Ceiling(layout.Metrics.Width) + 16);
                float left = Math.Clamp(p.X + (h.Size.X-width)/2, 0, _window.Width-width);
                var (tip, tail, top) = TravelArrow(h, Environment.TickCount64);
                var wing = tip + (tail - tip) * .4f;
                rt.DrawLine(tail, tip, _gold, 2.5f);
                rt.DrawLine(wing - new Vec(6, 0), tip, _gold, 2.5f);
                rt.DrawLine(wing + new Vec(6, 0), tip, _gold, 2.5f);
                rt.FillRectangle(new Rect(left, top, width, 23), _caption);
                rt.DrawTextLayout(new Vec(left+8, top+3), layout, _gold);
            }
            if (objective != null)
            {
                float available = Math.Max(1, _window.Width - 200);
                if (_objectiveLayout == null || objective != _objectiveText || available != _objectiveWidth)
                {
                    _objectiveLayout?.Dispose();
                    _objectiveLayout = _window.DWriteFactory.CreateTextLayout(objective, _font, available, 60);
                    _objectiveText = objective;
                    _objectiveWidth = available;
                }
                var label = _objectiveLayout;
                float height = Math.Max(35, MathF.Ceiling(label.Metrics.Height) + 18);
                float inset = height * .84f;
                float width = MathF.Ceiling(label.Metrics.Width) + 2*inset + 35;
                float left = (_window.Width - width) / 2;
                float top = ObjectiveCaptionTop(_window.Height, experienceBarTop, height);
                _art.Banner(left, top, width, height);
                _art.Icon(icon, new Vec(left + inset + 11, top + height/2), 22);
                rt.DrawTextLayout(new Vec(left + inset + 30, top + (height-label.Metrics.Height)/2), label, _gold, DrawTextOptions.Clip);
            }
        }
        finally { rt.EndDraw(); }
        _window.Present();
        _visible = true;
    }

    internal static Poe2Live.TravelHighlight? CheckpointHighlight(CampaignCheckpoint point, Vec player,
        Vec center, float scale, int width, int height)
    {
        var p = Project(new(point.X, point.Y), player, center, scale);
        var inset = new Vec(8, 8);
        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) ||
            p.X < inset.X || p.Y < inset.Y || p.X + inset.X >= width || p.Y + inset.Y >= height)
            return null;
        // Anchor to the projected checkpoint on the local map, independent of WorldScreen nodes.
        return new(p - inset, inset * 2, point.IsWaypoint ? "Сюда · путевая точка" : "Сюда · чекпоинт");
    }

    private float DrawHint(string hint, float top)
    {
        using var text = _window.DWriteFactory.CreateTextLayout(hint, _font, Math.Max(1, _window.Width - 16), _window.Height);
        float width = Math.Min(_window.Width, MathF.Ceiling(text.Metrics.Width) + 16);
        float height = Math.Max(23, MathF.Ceiling(text.Metrics.Height) + 6);
        float left = (_window.Width - width) / 2;
        var rt = _window.RenderTarget;
        rt.FillRectangle(new Rect(left, top, width, height), _caption);
        rt.DrawTextLayout(new Vec(left + 8, top + 3), text, _gold);
        return top + height + 4;
    }

    internal static float ObjectiveCaptionTop(int height, float? experienceBarTop, float captionHeight)
        => Math.Max(0, (experienceBarTop ?? height - 18) - captionHeight - 6);

    public void Dispose()
    {
        _terrain.Dispose();
        _objectiveLayout?.Dispose();
        _art.Dispose();
        _text.Dispose();
        _gold.Dispose();
        _caption.Dispose();
        _font.Dispose();
    }
}
