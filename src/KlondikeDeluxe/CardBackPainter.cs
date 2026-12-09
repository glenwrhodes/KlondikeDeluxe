using System.Windows;
using System.Windows.Media;
using static KlondikeDeluxe.Deco;

namespace KlondikeDeluxe;

/// <summary>
/// The card back: an ivory rim round a midnight-navy field with a fine gold lattice,
/// a stepped double gold border and a sunburst medallion with a four-point star.
/// Drawn in the 250 x 350 design space.
/// </summary>
public static class CardBackPainter
{
    private static readonly Point C = CardPainter.Centre;
    private static readonly Rect Field = new(9, 9, 232, 332);

    private static readonly Brush FieldFill = Frozen(new LinearGradientBrush(
        Color.FromRgb(0x1D, 0x2D, 0x52), Color.FromRgb(0x0E, 0x18, 0x30), new Point(0, 0), new Point(1, 1)));

    private static readonly Pen LatticePen = Frozen(new Pen(Gold, 0.6));

    public static void Draw(DrawingContext dc)
    {
        dc.DrawRoundedRectangle(Ivory, EdgePen, CardPainter.CardBounds, CardPainter.CornerRadius, CardPainter.CornerRadius);
        dc.DrawRoundedRectangle(FieldFill, null, Field, 7, 7);

        dc.PushClip(new RectangleGeometry(Field, 7, 7));
        DrawLattice(dc);
        dc.Pop();

        var outer = Field;
        outer.Inflate(-7, -7);
        dc.DrawGeometry(null, GoldHeavy, SteppedRect(outer, 10));
        var inner = outer;
        inner.Inflate(-4.5, -4.5);
        dc.DrawGeometry(null, GoldLight, SteppedRect(inner, 7));

        DrawCornerFans(dc, inner);
        DrawMedallion(dc);
    }

    private static void DrawLattice(DrawingContext dc)
    {
        dc.PushOpacity(0.35);
        const double step = 17;
        for (double d = -DesignSpan; d <= DesignSpan; d += step)
        {
            dc.DrawLine(LatticePen, new Point(C.X + d - 200, C.Y - 200), new Point(C.X + d + 200, C.Y + 200));
            dc.DrawLine(LatticePen, new Point(C.X + d + 200, C.Y - 200), new Point(C.X + d - 200, C.Y + 200));
        }
        dc.Pop();
    }

    private const double DesignSpan = 400;

    /// <summary>Quarter sunbursts tucked into each corner of the inner border.</summary>
    private static void DrawCornerFans(DrawingContext dc, Rect r)
    {
        var corners = new[]
        {
            (new Point(r.Left, r.Top), 0.0),
            (new Point(r.Right, r.Top), Math.PI / 2),
            (new Point(r.Right, r.Bottom), Math.PI),
            (new Point(r.Left, r.Bottom), 3 * Math.PI / 2),
        };
        dc.PushOpacity(0.85);
        foreach (var (p, from) in corners)
            dc.DrawGeometry(Gold, null, Sunburst(p, 26, rays: 6, fromAngle: from, toAngle: from + Math.PI / 2, fill: 0.5));
        dc.Pop();
    }

    private static void DrawMedallion(DrawingContext dc)
    {
        const double r = 58;
        dc.DrawEllipse(FieldFill, null, C, r + 7, r + 7);
        dc.PushOpacity(0.7);
        dc.DrawGeometry(Gold, null, Sunburst(C, r - 2, rays: 40));
        dc.Pop();
        dc.DrawEllipse(null, GoldHeavy, C, r, r);
        dc.DrawEllipse(null, GoldLight, C, r + 5, r + 5);
        dc.DrawEllipse(FieldFill, GoldLight, C, r * 0.55, r * 0.55);

        // Four-point star: tall vertical lozenge over a shorter horizontal one.
        dc.DrawGeometry(Gold, null, Polygon(C.X, C.Y - 28, C.X + 6, C.Y, C.X, C.Y + 28, C.X - 6, C.Y));
        dc.DrawGeometry(Gold, null, Polygon(C.X - 20, C.Y, C.X, C.Y - 5, C.X + 20, C.Y, C.X, C.Y + 5));
        dc.DrawEllipse(FieldFill, GoldLight, C, 3, 3);

        // Skyscraper rules above and below the medallion.
        foreach (var dx in new[] { -6.0, 0.0, 6.0 })
        {
            double reach = dx == 0 ? 0 : 12;
            dc.DrawLine(GoldLight, new Point(C.X + dx, 32 + reach), new Point(C.X + dx, C.Y - r - 8));
            dc.DrawLine(GoldLight, new Point(C.X + dx, C.Y + r + 8), new Point(C.X + dx, 318 - reach));
        }
    }

    /// <summary>Rectangle whose corners step inward: the classic deco frame.</summary>
    private static Geometry SteppedRect(Rect r, double s)
    {
        double l = r.Left, t = r.Top, rt = r.Right, b = r.Bottom;
        return Polygon(
            l + s, t, rt - s, t, rt - s, t + s, rt, t + s,
            rt, b - s, rt - s, b - s, rt - s, b, l + s, b,
            l + s, b - s, l, b - s, l, t + s, l + s, t + s);
    }
}
