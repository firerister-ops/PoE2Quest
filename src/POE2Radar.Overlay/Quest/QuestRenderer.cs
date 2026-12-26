using System.Numerics;
using POE2Radar.Core.Game;
using POE2Radar.Core.Pathfinding;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using Vec = System.Numerics.Vector2;

namespace POE2Radar.Overlay;

internal readonly record struct RenderContext(POE2Radar.Core.Game.Vector3? PlayerWorld, float[]? CameraMatrix,
    IReadOnlyList<(int x, int y)> Points, NavigationMode Mode, float LineSize, float CompassSize, float IconSize, QuestIcon Icon);

public sealed partial class OverlayRenderer : IDisposable
{
    private readonly OverlayWindow _window;
    private readonly ID2D1SolidColorBrush _text, _gold, _caption;
    private readonly QuestArt _art;
    private IDWriteTextLayout? _objectiveLayout;
    private (string? Title, string? Hint, string? Item) _banner;
    private float _objectiveWidth;
    private IDWriteTextFormat _font;
    private string _language = "ru";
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
        _font = CreateFont(_language);
        _terrain = new TerrainBitmap(rt);
    }

    private IDWriteTextFormat CreateFont(string language) => _window.DWriteFactory.CreateTextFormat(
        "Segoe UI", null, FontWeight.SemiBold, FontStyle.Normal, FontStretch.Normal, 13f, language);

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
        NavigationMode navigation = NavigationMode.Compass, int lineSize = 100, int compassSize = 100, int iconSize = 100,
        string? objectiveKey = null, Vec? compassTarget = null, Vec? actorTarget = null, string language = "ru")
    {
        DrawnSegments = 0;
        CornerSegments = 0;
        static float Scale(int percent) => Math.Clamp(percent, 50, 150) / 100f;
        float glyphScale = Scale(iconSize);
        if (_language != language)
        {
            var next = CreateFont(language);
            _font.Dispose();
            _font = next;
            _language = language;
            _objectiveLayout?.Dispose();
            _objectiveLayout = null;
        }
        string L(string? text) => QuestText.Text(text, language);
        var rawBanner = BannerLines(objective, hint, itemHint);
        var bannerIcon = QuestIcons.Resolve(objectiveKey, rawBanner.Title);
        var banner = BannerLines(L(objective), L(hint), L(itemHint));
        var icon = checkpoint != null && (map.IsVisible || navigation != NavigationMode.Compass)
            ? QuestIcon.Checkpoint : bannerIcon;
        var ctx = new RenderContext(world, camera, points, navigation, Scale(lineSize), Scale(compassSize), glyphScale, icon);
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
                    bool cedrus = objectiveKey is "freeCedrus" or "talkCedrus";
                    if (cedrus && mark.Name == "Boss_Arena_01") continue;
                    if (!cedrus && mark.Name == "CedrusLedgeFeature_01" && objectiveKey != null) continue;
                    bool hideaway = mark.CuratedName == "Одиг" && objectiveKey is "afterOdyg" or "enterHideaway";
                    if (hideaway && actorTarget == null) continue;
                    if (mark.Name == "DomesOverlook_Arena" && objectiveKey is "sicarius" or "magnusApproach" or "fight/magnus"
                        or "fightMagnus" or "findSeaGate" or "seaGate" or "openSeaGate" or "enterSquare" or "square") continue;
                    bool current = mark.Name switch
                    {
                        "Temples_Exit_01" => objectiveKey is "enterTombs" or "hallowed",
                        "Crypt_Transition_01" => objectiveKey == "crypt",
                        "GardenEntrance_01" => objectiveKey == "gardens",
                        "EstatesEntrance_01" => objectiveKey == "estates",
                        "EstatesDominusEntrance_01" => objectiveKey is "templar" or "enterEstate" or "estatesApproach",
                        "DiningArena" => objectiveKey is "dining" or "meetDining" or "placeBusts" or "fightSiro" or "undercroft",
                        "Tunnel_to_Den_Transition_01" => objectiveKey == "den",
                        "Den_PleasureDaddy_02" => objectiveKey is "armando" or "armandoRoom",
                        "Tunnels_CradleTransition_02" => objectiveKey == "cradle",
                        "ThickWall_BossEntrance_01" => objectiveKey is "toProcession" or "procession",
                        "AbyssWalkway_Boss_01" => objectiveKey is "nero" or "fight/nero" or "fightNero",
                        "Procession_Exit_01" => objectiveKey is "terraces" or "afterNero" or "enterTerraces",
                        "AltGT_DomesLookoutTower_01" => objectiveKey is "sicarius" or "magnusApproach" or "fight/magnus"
                            or "fightMagnus" or "findSeaGate" or "seaGate" or "openSeaGate" or "enterSquare" or "square",
                        "OriathSquare_Arena" => objectiveKey is "lumerius" or "squareApproach" or "fightLumerius",
                        _ => false
                    };
                    var position = current || mark.Name is "ArenaCombined_01" or "CedrusLedgeFeature_01" || mark.CuratedName == "Одиг"
                        ? actorTarget ?? mark.Center : mark.Center;
                    var p = Project(position, player, center, scale);
                    if (p.X < -270 || p.Y < -16 || p.X > _window.Width+16 || p.Y > _window.Height+16) continue;
                    var name = hideaway ? "Укрытие Седруса" : mark.CuratedName ?? mark.Name;
                    var key = hideaway || current ? objectiveKey : name == "Седрус" ? objectiveKey ?? "freeCedrus" : name == "Одиг" ? "odyg" : null;
                    _art.Icon(QuestIcons.Resolve(key, name), p, 16*glyphScale);
                    rt.DrawText(L(name), _font, new Rect(p.X+10*glyphScale,p.Y-9,250,20),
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
                        _art.Icon(QuestIcon.Search, p - new Vec(0, 22*glyphScale), 22*glyphScale);
                        using var label = _window.DWriteFactory.CreateTextLayout(L(search.Label), _font, _window.Width, 24);
                        rt.DrawTextLayout(p - new Vec(label.Metrics.Width / 2, label.Metrics.Height / 2), label, _gold);
                    }
                var rewardTarget = objectiveKey is "finalBook" or "shambrin" ? actorTarget : null;
                DrawPaths(rt, ctx, player, center, scale, rewardTarget);
                if (highlight == null && checkpoint is { } warp)
                    highlight = CheckpointHighlight(warp.To, player, center, scale, _window.Width, _window.Height);
            }
            else
            {
                DrawPathsWorld(rt, ctx, player, compassTarget);
                if (map.Corner is { } corner && points.Count > 0) DrawCorner(rt, ctx, player, corner);
            }

            if (highlight is { } h)
            {
                var p = h.TopLeft;
                rt.DrawRectangle(new Rect(p.X-3, p.Y-3, h.Size.X+6, h.Size.Y+6), _gold, 2f);
                using var layout = _window.DWriteFactory.CreateTextLayout(L(h.Label), _font, _window.Width, 24);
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
            if (banner.Title is { } title)
            {
                float available = Math.Max(1, _window.Width - 160);
                if (_objectiveLayout == null || banner != _banner || available != _objectiveWidth)
                {
                    var text = title;
                    if (banner.Hint != null) text += "\n" + banner.Hint;
                    if (banner.Item != null) text += "\n" + banner.Item;
                    _objectiveLayout?.Dispose();
                    _objectiveLayout = _window.DWriteFactory.CreateTextLayout(text, _font, available, _window.Height);
                    if (text.Length > title.Length)
                        _objectiveLayout.SetFontSize(12f, new TextRange((uint)title.Length, (uint)(text.Length - title.Length)));
                    _banner = banner;
                    _objectiveWidth = available;
                }
                var label = _objectiveLayout;
                float iconDiameter = 22 * glyphScale;
                float height = MathF.Max(MathF.Max(35, iconDiameter + 12), MathF.Ceiling(label.Metrics.Height) + 18);
                float inset = QuestArt.BannerInset(height);
                float width = MathF.Ceiling(label.Metrics.Width) + 2*inset + iconDiameter + 13;
                float left = (_window.Width - width) / 2;
                float top = ObjectiveCaptionTop(_window.Height, experienceBarTop, height);
                _art.Banner(left, top, width, height);
                _art.Icon(bannerIcon, new Vec(left + inset + iconDiameter/2, top + height/2), iconDiameter);
                rt.DrawTextLayout(new Vec(left + inset + iconDiameter + 8, top + (height-label.Metrics.Height)/2), label, _gold, DrawTextOptions.Clip);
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

    internal static (string? Title, string? Hint, string? Item) BannerLines(string? objective, string? hint, string? item)
    {
        static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) || s.Trim() == "—" ? null : s.Trim();
        objective = Clean(objective);
        hint = Clean(hint);
        item = Clean(item);
        var title = objective ?? hint ?? item;
        if (hint == title) hint = null;
        if (item == title || item == hint) item = null;
        return (title, hint, item);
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
