using System.Numerics;
using System.Windows.Media.Imaging;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using Vec = System.Numerics.Vector2;

namespace POE2Radar.Overlay;

internal sealed class QuestArt : IDisposable
{
    private readonly ID2D1RenderTarget _target;
    private readonly ID2D1Bitmap _hud, _actions, _items;

    // Bounds in source pixels. The artwork has slightly uneven gutters.
    private static readonly int[] ActionX = [8, 262, 505, 741, 982, 1248];
    private static readonly int[] ActionY = [10, 257, 507, 747, 979, 1246];
    private static readonly int[] ItemX = [0, 217, 423, 624, 832, 1031, 1254];
    private static readonly int[] ItemY = [0, 230, 453, 646, 844, 1037, 1254];

    public QuestArt(ID2D1RenderTarget target)
    {
        _target = target;
        _hud = Load("02-hud.png");
        try
        {
            _actions = Load("03-icons.png");
            _items = Load("04-items.png");
        }
        catch
        {
            _hud.Dispose();
            _actions?.Dispose();
            throw;
        }
    }

    private unsafe ID2D1Bitmap Load(string file)
    {
        using var stream = typeof(QuestArt).Assembly.GetManifestResourceStream("QuestArt." + file)
            ?? throw new FileNotFoundException(file);
        var source = new BitmapImage();
        source.BeginInit();
        source.CacheOption = BitmapCacheOption.OnLoad;
        source.StreamSource = stream;
        source.DecodePixelWidth = file == "02-hud.png" ? 768 : 627;
        source.EndInit();
        var bitmap = new FormatConvertedBitmap(source, System.Windows.Media.PixelFormats.Pbgra32, null, 0);
        int stride = bitmap.PixelWidth * 4;
        var pixels = new byte[stride * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, stride, 0);
        var props = new BitmapProperties(new Vortice.DCommon.PixelFormat(
            Vortice.DXGI.Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied));
        fixed (byte* data = pixels)
            return _target.CreateBitmap(new SizeI(bitmap.PixelWidth, bitmap.PixelHeight), (nint)data, (uint)stride, props);
    }

    private void Blit(ID2D1Bitmap sheet, Rect destination, float x, float y, float w, float h)
        => _target.DrawBitmap(sheet, destination, 1, BitmapInterpolationMode.Linear, new Rect(x/2, y/2, w/2, h/2));

    public void Icon(QuestIcon icon, Vec center, float size)
    {
        bool item = icon >= QuestIcon.Wolf;
        int index = (int)icon - (item ? (int)QuestIcon.Wolf : 0);
        var xs = item ? ItemX : ActionX;
        var ys = item ? ItemY : ActionY;
        int column = index % (xs.Length - 1), row = index / (xs.Length - 1);
        int x = xs[column], y = ys[row];
        Blit(item ? _items : _actions, new Rect(center.X-size/2, center.Y-size/2, size, size),
            x+3, y+3, xs[column+1]-x-6, ys[row+1]-y-6);
    }

    public void Pointer(Vec center, Vec direction, float size, bool compass)
    {
        var old = _target.Transform;
        _target.Transform = Matrix3x2.CreateRotation(MathF.Atan2(direction.X, -direction.Y), center);
        try
        {
            if (compass)
                Blit(_hud, new Rect(center.X-56*size, center.Y-43*size, 112*size, 66*size), 151, 70, 616, 368);
            else
                Blit(_hud, new Rect(center.X-9*size, center.Y-7*size, 18*size, 14*size), 844, 205, 164, 125);
        }
        finally { _target.Transform = old; }
    }

    public void Diamond(Vec center, float radius) =>
        Blit(_hud, new Rect(center.X-radius, center.Y-radius, radius*2, radius*2), 1060, 188, 156, 162);

    internal static float BannerInset(float height) => Math.Min(54, height * .84f);

    public void Banner(float x, float y, float width, float height)
    {
        // Only sample the blank strip between the left cap and the example icon.
        float cap = BannerInset(height);
        Blit(_hud, new Rect(x, y, cap, height), 44, 682, 174, 207);
        Blit(_hud, new Rect(x+cap, y, width-2*cap, height), 220, 682, 10, 207);
        Blit(_hud, new Rect(x+width-cap, y, cap, height), 1318, 682, 174, 207);
    }

    public void Dispose()
    {
        _hud.Dispose();
        _actions.Dispose();
        _items.Dispose();
    }
}
