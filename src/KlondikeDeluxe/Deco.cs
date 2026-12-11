using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>
/// The shared art-deco palette and drawing helpers used by every card painter.
/// All brushes and pens are frozen, so they are cheap to share across frames.
/// </summary>
public static class Deco
{
    public static readonly Typeface IndexFace =
        new(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Condensed);
    public static readonly Typeface LegendFace =
        new(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    /// <summary>Button labels: heavier than the legend face, so they read at a glance and in a video.</summary>
    public static readonly Typeface ButtonFace =
        new(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    /// <summary>A bright gold for lettering on navy: the metallic gold's dark bands make small text muddy.</summary>
    public static readonly Brush LabelGold = Frozen(new LinearGradientBrush(
        Color.FromRgb(0xFA, 0xE8, 0xAE), Color.FromRgb(0xE2, 0xC0, 0x6A), new Point(0, 0), new Point(0, 1)));

    public static readonly Color InkColor = Color.FromRgb(0x16, 0x16, 0x1C);
    public static readonly Color CrimsonColor = Color.FromRgb(0xA6, 0x17, 0x2B);
    public static readonly Color NavyColor = Color.FromRgb(0x17, 0x25, 0x44);

    public static readonly Brush Ink = Solid(InkColor);
    public static readonly Brush Crimson = Solid(CrimsonColor);
    public static readonly Brush Skin = Solid(Color.FromRgb(0xF1, 0xE0, 0xC2));
    public static readonly Brush Shade = Solid(Color.FromArgb(0x0E, 0, 0, 0));

    public static readonly Brush Ivory = Frozen(new LinearGradientBrush(
        new GradientStopCollection
        {
            new(Color.FromRgb(0xFC, 0xF8, 0xEE), 0.0),
            new(Color.FromRgb(0xF4, 0xEC, 0xD9), 0.6),
            new(Color.FromRgb(0xEC, 0xE1, 0xC8), 1.0),
        }, new Point(0, 0), new Point(1, 1)));

    /// <summary>Metallic gold: bands of light and dark so lines catch the light.</summary>
    public static readonly Brush Gold = Frozen(new LinearGradientBrush(
        new GradientStopCollection
        {
            new(Color.FromRgb(0x8E, 0x68, 0x22), 0.00),
            new(Color.FromRgb(0xE4, 0xC8, 0x72), 0.30),
            new(Color.FromRgb(0xA8, 0x82, 0x32), 0.52),
            new(Color.FromRgb(0xF0, 0xD9, 0x8A), 0.75),
            new(Color.FromRgb(0x8E, 0x68, 0x22), 1.00),
        }, new Point(0, 0), new Point(1, 1)));

    public static readonly Brush SunburstTint = Frozen(new RadialGradientBrush(
        Color.FromArgb(0x70, 0xE9, 0xD3, 0x92), Color.FromArgb(0x00, 0xE9, 0xD3, 0x92)));

    public static readonly Pen EdgePen = Frozen(new Pen(Solid(Color.FromRgb(0x5E, 0x52, 0x3C)), 0.9));
    public static readonly Pen GoldHeavy = Frozen(new Pen(Gold, 1.7) { LineJoin = PenLineJoin.Miter });
    public static readonly Pen GoldLight = Frozen(new Pen(Gold, 0.7) { LineJoin = PenLineJoin.Miter });
    public static readonly Pen InkLine = Frozen(new Pen(Ink, 0.9) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });

    /// <summary>Ink colour for a suit: crimson for hearts and diamonds, black for clubs and spades.</summary>
    public static Brush SuitInk(Suit suit) => suit is Suit.Hearts or Suit.Diamonds ? Crimson : Ink;

    /// <summary>Gold rays fanning out from <paramref name="c"/> between two angles (radians, 0 = right, clockwise).</summary>
    public static Geometry Sunburst(Point c, double radius, int rays, double fromAngle = 0, double toAngle = 2 * Math.PI, double fill = 0.45)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            double step = (toAngle - fromAngle) / rays;
            for (int i = 0; i < rays; i++)
            {
                double a0 = fromAngle + i * step + step * (1 - fill) / 2, a1 = a0 + step * fill;
                ctx.BeginFigure(c, isFilled: true, isClosed: true);
                ctx.LineTo(new Point(c.X + radius * Math.Cos(a0), c.Y + radius * Math.Sin(a0)), false, false);
                ctx.LineTo(new Point(c.X + radius * Math.Cos(a1), c.Y + radius * Math.Sin(a1)), false, false);
            }
        }
        geo.Freeze();
        return geo;
    }

    /// <summary>A closed polygon through the given points (x0, y0, x1, y1, ...).</summary>
    public static Geometry Polygon(params double[] xy)
    {
        var points = new List<Point>();
        for (int i = 0; i + 1 < xy.Length; i += 2)
            points.Add(new Point(xy[i], xy[i + 1]));
        return Polygon(points);
    }

    public static Geometry Polygon(IReadOnlyList<Point> points)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(points[0], isFilled: true, isClosed: true);
            ctx.PolyLineTo(points.Skip(1).ToList(), isStroked: true, isSmoothJoin: false);
        }
        geo.Freeze();
        return geo;
    }

    public static Geometry Path(string pathData)
    {
        var g = Geometry.Parse(pathData);
        g.Freeze();
        return g;
    }

    /// <summary>Text outline with its top-left at (0, 0).</summary>
    public static Geometry Text(string s, Typeface face, double size, out double advance)
    {
        var ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Ink, 1.0);
        advance = ft.WidthIncludingTrailingWhitespace;
        return ft.BuildGeometry(new Point(0, 0));
    }

    /// <summary>Widely letter-spaced capitals, centred on <paramref name="centreX"/>.</summary>
    public static void DrawTrackedText(DrawingContext dc, string text, Brush brush, double size, double tracking, double centreX, double top,
        Typeface? face = null)
    {
        var glyphs = new List<(Geometry Shape, double Advance)>();
        foreach (char ch in text)
            glyphs.Add((Text(ch.ToString(), face ?? LegendFace, size, out double advance), advance));

        double total = glyphs.Sum(g => g.Advance) + tracking * (glyphs.Count - 1);
        double x = centreX - total / 2;
        foreach (var (shape, advance) in glyphs)
        {
            dc.PushTransform(new TranslateTransform(x, top));
            dc.DrawGeometry(brush, null, shape);
            dc.Pop();
            x += advance + tracking;
        }
    }

    /// <summary>How wide <see cref="DrawTrackedText"/> draws <paramref name="text"/>, for lining it up on its left or right end.</summary>
    public static double TrackedWidth(string text, double size, double tracking, Typeface? face = null)
    {
        double total = 0;
        foreach (char ch in text)
        {
            Text(ch.ToString(), face ?? LegendFace, size, out double advance);
            total += advance;
        }
        return total + tracking * Math.Max(text.Length - 1, 0);
    }

    public static SolidColorBrush Solid(Color c) => Frozen(new SolidColorBrush(c));

    public static T Frozen<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
