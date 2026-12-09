using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>
/// Draws art-deco card faces. Everything is laid out in a fixed 250 x 350 design
/// space and scaled to the target rectangle, so line weights and detail stay in
/// proportion at any size.
/// </summary>
public static class CardPainter
{
    public const double DesignWidth = 250;
    public const double DesignHeight = 350;
    public const double AspectRatio = DesignWidth / DesignHeight;

    private const double CornerRadius = 13;
    private static readonly Rect CardBounds = new(0, 0, DesignWidth, DesignHeight);
    private static readonly Point MedallionCentre = new(125, 168);
    private const double MedallionRadius = 84;

    // Corner index: the frame steps around this notch in each corner.
    private const double NotchWidth = 34, NotchHeight = 72, NotchChamfer = 7;

    private static readonly Typeface IndexFace =
        new(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Condensed);
    private static readonly Typeface LegendFace =
        new(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    private static readonly Brush Ink = Frozen(new SolidColorBrush(Color.FromRgb(0x16, 0x16, 0x1C)));

    private static readonly Brush Ivory = Frozen(new LinearGradientBrush(
        new GradientStopCollection
        {
            new(Color.FromRgb(0xFC, 0xF8, 0xEE), 0.0),
            new(Color.FromRgb(0xF4, 0xEC, 0xD9), 0.6),
            new(Color.FromRgb(0xEC, 0xE1, 0xC8), 1.0),
        }, new Point(0, 0), new Point(1, 1)));

    /// <summary>Metallic gold: bands of light and dark so lines catch the light.</summary>
    private static readonly Brush Gold = Frozen(new LinearGradientBrush(
        new GradientStopCollection
        {
            new(Color.FromRgb(0x8E, 0x68, 0x22), 0.00),
            new(Color.FromRgb(0xE4, 0xC8, 0x72), 0.30),
            new(Color.FromRgb(0xA8, 0x82, 0x32), 0.52),
            new(Color.FromRgb(0xF0, 0xD9, 0x8A), 0.75),
            new(Color.FromRgb(0x8E, 0x68, 0x22), 1.00),
        }, new Point(0, 0), new Point(1, 1)));

    private static readonly Brush SunburstTint = Frozen(new RadialGradientBrush(
        Color.FromArgb(0x70, 0xE9, 0xD3, 0x92), Color.FromArgb(0x00, 0xE9, 0xD3, 0x92)));

    private static readonly Pen EdgePen = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromRgb(0x5E, 0x52, 0x3C))), 0.9));
    private static readonly Pen GoldHeavy = Frozen(new Pen(Gold, 1.7) { LineJoin = PenLineJoin.Miter });
    private static readonly Pen GoldLight = Frozen(new Pen(Gold, 0.7) { LineJoin = PenLineJoin.Miter });

    /// <summary>Largest card rectangle of the right shape that fits <paramref name="height"/>, centred on <paramref name="centre"/>.</summary>
    public static Rect CardRect(Point centre, double height)
    {
        double width = height * AspectRatio;
        return new Rect(centre.X - width / 2, centre.Y - height / 2, width, height);
    }

    /// <summary>Maps a point in the 250 x 350 design space onto a drawn card.</summary>
    public static Point DesignToTarget(Rect target, Point design) =>
        new(target.X + design.X * target.Width / DesignWidth, target.Y + design.Y * target.Height / DesignHeight);

    public static void DrawFace(DrawingContext dc, Card card, Rect target)
    {
        double scale = target.Height / DesignHeight;
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, target.X, target.Y));

        DrawShadow(dc);
        dc.DrawRoundedRectangle(Ivory, EdgePen, CardBounds, CornerRadius, CornerRadius);
        DrawFrame(dc);
        DrawIndex(dc, card);
        dc.PushTransform(new RotateTransform(180, DesignWidth / 2, DesignHeight / 2));
        DrawIndex(dc, card);
        dc.Pop();

        if (card.Rank == Rank.Ace)
            DrawAceMedallion(dc, card);
        else
            throw new NotSupportedException($"{card} artwork is not drawn yet");

        dc.Pop();
    }

    /// <summary>Soft drop shadow: stacked translucent rounded rects, offset down and right.</summary>
    private static void DrawShadow(DrawingContext dc)
    {
        var shade = Frozen(new SolidColorBrush(Color.FromArgb(0x0E, 0, 0, 0)));
        for (int i = 6; i >= 1; i--)
        {
            var r = CardBounds;
            r.Offset(2.5, 5);
            r.Inflate(i * 1.3, i * 1.3);
            dc.DrawRoundedRectangle(shade, null, r, CornerRadius + i, CornerRadius + i);
        }
    }

    /// <summary>Double gold rule that steps in around the corner indices.</summary>
    private static void DrawFrame(DrawingContext dc)
    {
        dc.DrawGeometry(null, GoldHeavy, NotchedFrame(new Rect(10, 10, 230, 330)));
        dc.DrawGeometry(null, GoldLight, NotchedFrame(new Rect(14.5, 14.5, 221, 321)));
    }

    private static Geometry NotchedFrame(Rect r)
    {
        double l = r.Left, t = r.Top, rt = r.Right, b = r.Bottom;
        double w = NotchWidth, h = NotchHeight, c = NotchChamfer;
        var points = new[]
        {
            new Point(l + w, t), new Point(rt - w, t),
            new Point(rt - w, t + h - c), new Point(rt - w + c, t + h), new Point(rt, t + h),
            new Point(rt, b - h), new Point(rt - w + c, b - h), new Point(rt - w, b - h + c),
            new Point(rt - w, b), new Point(l + w, b),
            new Point(l + w, b - h + c), new Point(l + w - c, b - h), new Point(l, b - h),
            new Point(l, t + h), new Point(l + w - c, t + h), new Point(l + w, t + h - c),
        };
        return Polygon(points);
    }

    /// <summary>Rank and small suit pip in the top-left notch.</summary>
    private static void DrawIndex(DrawingContext dc, Card card)
    {
        const double centreX = 26;
        var rank = Text(card.RankLabel, IndexFace, 36);
        var rb = rank.Bounds;
        dc.PushTransform(new TranslateTransform(centreX - (rb.Left + rb.Width / 2), 17 - rb.Top));
        dc.DrawGeometry(Ink, null, rank);
        dc.Pop();

        dc.DrawGeometry(Ink, null, SuitShapes.Place(card.Suit, new Rect(centreX - 9.5, 52, 19, 20)));
    }

    /// <summary>Ace centrepiece: gold sunburst in a double ring, large inlaid pip, skyscraper rules and legend.</summary>
    private static void DrawAceMedallion(DrawingContext dc, Card card)
    {
        var c = MedallionCentre;
        double r = MedallionRadius;

        // Skyscraper rules: three gold verticals rising from the medallion to the frame,
        // and falling to the legend, the centre one longest.
        foreach (var (dx, inset) in new[] { (-7.0, 10.0), (0.0, 0.0), (7.0, 10.0) })
        {
            dc.DrawLine(GoldLight, new Point(c.X + dx, 15 + inset), new Point(c.X + dx, c.Y - r - 5));
            dc.DrawLine(GoldLight, new Point(c.X + dx, c.Y + r + 5), new Point(c.X + dx, 285 - inset / 2));
        }

        // Sunburst
        dc.DrawEllipse(SunburstTint, null, c, r, r);
        dc.PushOpacity(0.55);
        dc.DrawGeometry(Gold, null, Sunburst(c, r - 2, rays: 48));
        dc.Pop();
        dc.DrawEllipse(null, GoldHeavy, c, r, r);
        dc.DrawEllipse(null, GoldLight, c, r + 5, r + 5);

        // Ivory disc so the pip reads cleanly over the rays.
        dc.DrawEllipse(Ivory, GoldLight, c, r * 0.68, r * 0.68);

        // The pip, with a gold inlay line following the outline of its body (not the stem).
        var pip = new Rect(c.X - 44, c.Y - 49, 88, 96);
        dc.DrawGeometry(Ink, null, SuitShapes.Place(card.Suit, pip));
        var inlay = pip;
        inlay.Inflate(-9, -10);
        inlay.Offset(0, -2);
        var body = new RectangleGeometry(new Rect(inlay.X - 2, inlay.Y - 2, inlay.Width + 4, inlay.Height * 0.78 + 2));
        var stemGap = new RectangleGeometry(new Rect(inlay.X + inlay.Width * 0.4, inlay.Y + inlay.Height * 0.66, inlay.Width * 0.2, inlay.Height));
        dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, body, stemGap));
        dc.DrawGeometry(null, GoldLight, SuitShapes.Place(card.Suit, inlay));
        dc.Pop();

        // Legend
        DrawTrackedText(dc, "KLONDIKE DELUXE", LegendFace, 8.5, tracking: 2.6, centreX: c.X, top: 291);
    }

    private static Geometry Sunburst(Point c, double radius, int rays)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            double step = 2 * Math.PI / rays;
            for (int i = 0; i < rays; i++)
            {
                double a0 = i * step, a1 = a0 + step * 0.45;
                ctx.BeginFigure(c, isFilled: true, isClosed: true);
                ctx.LineTo(new Point(c.X + radius * Math.Cos(a0), c.Y + radius * Math.Sin(a0)), false, false);
                ctx.LineTo(new Point(c.X + radius * Math.Cos(a1), c.Y + radius * Math.Sin(a1)), false, false);
            }
        }
        geo.Freeze();
        return geo;
    }

    private static void DrawTrackedText(DrawingContext dc, string text, Typeface face, double size, double tracking, double centreX, double top)
    {
        var glyphs = new List<(Geometry Shape, double Advance)>();
        foreach (char ch in text)
            glyphs.Add((Text(ch.ToString(), face, size, out double advance), advance));

        double total = glyphs.Sum(g => g.Advance) + tracking * (glyphs.Count - 1);
        double x = centreX - total / 2;
        foreach (var (shape, advance) in glyphs)
        {
            dc.PushTransform(new TranslateTransform(x, top));
            dc.DrawGeometry(Gold, null, shape);
            dc.Pop();
            x += advance + tracking;
        }
    }

    private static Geometry Text(string s, Typeface face, double size) => Text(s, face, size, out _);

    private static Geometry Text(string s, Typeface face, double size, out double advance)
    {
        var ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Ink, 1.0);
        advance = ft.WidthIncludingTrailingWhitespace;
        return ft.BuildGeometry(new Point(0, 0));
    }

    private static Geometry Polygon(IReadOnlyList<Point> points)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(points[0], isFilled: false, isClosed: true);
            ctx.PolyLineTo(points.Skip(1).ToList(), isStroked: true, isSmoothJoin: false);
        }
        geo.Freeze();
        return geo;
    }

    private static T Frozen<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
