using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KlondikeDeluxe;

/// <summary>Green baize: radial base colour, fine fibre noise, soft vignette.</summary>
public static class Felt
{
    private const int NoiseTileSize = 256;

    private static readonly Brush BaseBrush = Freeze(new RadialGradientBrush
    {
        Center = new Point(0.5, 0.42),
        GradientOrigin = new Point(0.5, 0.42),
        RadiusX = 0.75,
        RadiusY = 0.85,
        GradientStops =
        {
            new GradientStop(Color.FromRgb(0x2A, 0x86, 0x4E), 0.0),
            new GradientStop(Color.FromRgb(0x1B, 0x6B, 0x3D), 0.55),
            new GradientStop(Color.FromRgb(0x0E, 0x45, 0x27), 1.0),
        },
    });

    private static readonly Brush VignetteBrush = Freeze(new RadialGradientBrush
    {
        Center = new Point(0.5, 0.45),
        GradientOrigin = new Point(0.5, 0.45),
        RadiusX = 0.72,
        RadiusY = 0.78,
        GradientStops =
        {
            new GradientStop(Color.FromArgb(0x00, 0, 0, 0), 0.55),
            new GradientStop(Color.FromArgb(0x70, 0, 0, 0), 1.0),
        },
    });

    private static readonly Brush NoiseBrush = Freeze(new ImageBrush(CreateNoiseTile())
    {
        TileMode = TileMode.Tile,
        Viewport = new Rect(0, 0, NoiseTileSize, NoiseTileSize),
        ViewportUnits = BrushMappingMode.Absolute,
        Stretch = Stretch.None,
        Opacity = 0.55,
    });

    public static void Draw(DrawingContext dc, Rect bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        dc.DrawRectangle(BaseBrush, null, bounds);
        dc.DrawRectangle(NoiseBrush, null, bounds);
        dc.DrawRectangle(VignetteBrush, null, bounds);
    }

    /// <summary>
    /// Fixed-seed speckle of faint light and dark pixels, so every run
    /// (and every recorded frame) has exactly the same felt.
    /// </summary>
    private static BitmapSource CreateNoiseTile()
    {
        var rng = new Random(0x6E17);
        var pixels = new byte[NoiseTileSize * NoiseTileSize * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            bool light = rng.Next(2) == 0;
            byte alpha = (byte)rng.Next(0, 22);
            byte value = light ? alpha : (byte)0; // premultiplied: white*alpha or black
            pixels[i] = value;       // B
            pixels[i + 1] = value;   // G
            pixels[i + 2] = value;   // R
            pixels[i + 3] = alpha;   // A
        }
        var bmp = BitmapSource.Create(NoiseTileSize, NoiseTileSize, 96, 96,
            PixelFormats.Pbgra32, null, pixels, NoiseTileSize * 4);
        bmp.Freeze();
        return bmp;
    }

    private static T Freeze<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
