using System.Windows;
using System.Windows.Media;
using Klondike.Core;
using static KlondikeDeluxe.Deco;

namespace KlondikeDeluxe;

/// <summary>
/// Jack, Queen and King: a stylised double-ended bust in a gold-ruled panel.
/// The top half is drawn once and repeated upside down for the bottom half,
/// like a traditional court card. All coordinates are in the 250 x 350 design space.
/// </summary>
public static class CourtPainter
{
    private const double Cx = 125, Mid = 175;
    private static readonly Rect Panel = new(56, 40, 138, 270);

    private static readonly Brush PanelFill = Frozen(new LinearGradientBrush(
        new GradientStopCollection
        {
            new(Color.FromRgb(0xF5, 0xEA, 0xCF), 0.0),
            new(Color.FromRgb(0xEA, 0xD7, 0xAC), 0.5),
            new(Color.FromRgb(0xF5, 0xEA, 0xCF), 1.0),
        }, new Point(0, 0), new Point(0, 1)));

    private static readonly Brush NightGarment = Solid(Color.FromRgb(0x1C, 0x22, 0x36));
    private static readonly Pen InkFine = Frozen(new Pen(Ink, 0.7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round });
    private static readonly Pen CrimsonFine = Frozen(new Pen(Crimson, 0.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
    private static readonly Pen GoldTrim = Frozen(new Pen(Gold, 1.2) { LineJoin = PenLineJoin.Miter });

    public static void Draw(DrawingContext dc, Card card)
    {
        var panel = ChamferedRect(Panel, 8);
        dc.DrawGeometry(PanelFill, GoldHeavy, panel);

        var garment = card.IsRed ? Crimson : NightGarment;
        for (int end = 0; end < 2; end++)
        {
            dc.PushTransform(new RotateTransform(end * 180, Cx, Mid));
            dc.PushClip(new RectangleGeometry(new Rect(Panel.X + 1, Panel.Y + 1, Panel.Width - 2, Mid - Panel.Y - 1)));
            DrawHalf(dc, card, garment);
            dc.Pop();
            dc.Pop();
        }

        var inner = Panel;
        inner.Inflate(-4, -4);
        dc.DrawGeometry(null, GoldLight, ChamferedRect(inner, 6));

        // Divider with the suit in a small medallion.
        dc.DrawLine(GoldHeavy, new Point(Panel.Left + 4, Mid), new Point(Panel.Right - 4, Mid));
        dc.DrawEllipse(Ivory, GoldHeavy, new Point(Cx, Mid), 11, 11);
        dc.DrawGeometry(SuitInk(card.Suit), null, SuitShapes.Place(card.Suit, new Rect(Cx - 6.5, Mid - 7, 13, 14)));
    }

    private static void DrawHalf(DrawingContext dc, Card card, Brush garment)
    {
        var head = new Point(Cx, 92);

        dc.PushOpacity(0.3);
        dc.DrawGeometry(Gold, null, Sunburst(head, 95, rays: 36));
        dc.Pop();

        // Things held or worn behind the figure.
        switch (card.Rank)
        {
            case Rank.King: DrawSword(dc); break;
            case Rank.Queen: DrawFanHeaddress(dc, head); DrawSceptre(dc, card); break;
            default: DrawStaff(dc); break;
        }

        DrawBody(dc, card, garment);

        // Neck and head
        dc.DrawRectangle(Skin, InkLine, new Rect(Cx - 7, 106, 14, 16));
        dc.DrawEllipse(Skin, InkLine, head, 16, 19);
        DrawFace(dc, head);

        switch (card.Rank)
        {
            case Rank.King: DrawKingHead(dc); break;
            case Rank.Queen: DrawQueenHair(dc); break;
            default: DrawJackHead(dc, garment); break;
        }
    }

    /// <summary>
    /// Shoulders and chest: suit-coloured robe with gold pinstripes, a gold-edged V lapel,
    /// a row of buttons and a gold belt at the divider that separates the two halves.
    /// </summary>
    private static void DrawBody(DrawingContext dc, Card card, Brush garment)
    {
        var torso = Path("M72,176 L77,140 Q81,124 100,120 L150,120 Q169,124 173,140 L178,176 Z");
        dc.DrawGeometry(garment, GoldTrim, torso);

        dc.PushClip(torso);
        foreach (double x in new[] { 86.0, 92.0, 158.0, 164.0 })
            dc.DrawLine(GoldLight, new Point(x, 120), new Point(x, 176));
        dc.Pop();

        // Lapels: ivory V with a gold edge, then the buttons below it.
        dc.DrawGeometry(Ivory, null, Polygon(104, 120, 146, 120, Cx, 150));
        dc.DrawGeometry(null, GoldTrim, Open(new Point(100, 120), new Point(Cx, 155), new Point(150, 120)));
        dc.DrawGeometry(null, GoldLight, Open(new Point(104, 120), new Point(Cx, 150), new Point(146, 120)));
        foreach (double y in new[] { 159.0, 165.0 })
            dc.DrawEllipse(Gold, InkFine, new Point(Cx, y), 1.9, 1.9);

        if (card.Rank == Rank.Queen)
        {
            // Pearl collar along the neckline.
            for (int i = 0; i <= 8; i++)
            {
                double t = i / 8.0;
                var p = new Point(108 + 34 * t, 121 + 12 * Math.Sin(Math.PI * t));
                dc.DrawEllipse(Ivory, InkFine, p, 1.8, 1.8);
            }
        }

        // Belt at the divider (the mirrored half completes it).
        dc.DrawRectangle(Gold, InkFine, new Rect(73, 169, 104, 8));
    }

    /// <summary>Closed eyes, a single-line nose and a small crimson mouth: a calm deco mask.</summary>
    private static void DrawFace(DrawingContext dc, Point head)
    {
        dc.DrawGeometry(null, InkFine, Path("M115.5,90 Q119,92.8 122.5,90 M127.5,90 Q131,92.8 134.5,90"));
        dc.DrawGeometry(null, InkFine, Path("M114.5,86 Q119,84 122.5,85.5 M127.5,85.5 Q131,84 135.5,86"));
        dc.DrawGeometry(null, InkFine, Path("M125.5,91 L123.6,99 L126.4,99.6"));
        dc.DrawGeometry(null, CrimsonFine, Path("M121.8,104 Q125,106.2 128.2,104"));
    }

    private static void DrawKingHead(DrawingContext dc)
    {
        // Squared-off pointed beard.
        dc.DrawGeometry(Ink, null, Path("M108.5,94 Q109,113 125,124 Q141,113 141.5,94 Q137,107 125,108.5 Q113,107 108.5,94 Z"));
        dc.DrawGeometry(Ink, null, Path("M118,103 Q125,100.5 132,103 Q125,104.5 118,103 Z"));
        dc.DrawGeometry(Crimson, null, Path("M122,104.8 Q125,106 128,104.8 Q125,107 122,104.8 Z"));

        // Stepped ziggurat crown with a jewel.
        var crown = Polygon(103, 79, 103, 62, 111, 68, 117, 53, 125, 63, 133, 53, 139, 68, 147, 62, 147, 79);
        dc.DrawGeometry(Gold, InkFine, crown);
        dc.DrawRectangle(Gold, InkFine, new Rect(102, 74, 46, 6));
        dc.DrawGeometry(Crimson, InkFine, Polygon(Cx, 65, 129, 70, Cx, 75, 121, 70));
    }

    private static void DrawFanHeaddress(DrawingContext dc, Point head)
    {
        var c = new Point(head.X, head.Y - 8);
        dc.DrawGeometry(Gold, null, Sunburst(c, 36, rays: 11, fromAngle: Math.PI, toAngle: 2 * Math.PI, fill: 0.6));
        dc.DrawGeometry(null, GoldTrim, Path($"M{c.X - 38},{c.Y} A38,38 0 0 1 {c.X + 38},{c.Y}"));
    }

    private static void DrawQueenHair(DrawingContext dc)
    {
        // A sleek 1920s bob with a straight fringe, and drop earrings.
        dc.DrawGeometry(Ink, null, Path("M106.5,101 Q103,71 125,70.5 Q147,71 143.5,101 L139,101 Q140,88 136,84 L114,84 Q110,88 111,101 Z"));
        dc.DrawGeometry(null, GoldTrim, Path("M108,79 Q125,73 142,79"));
        dc.DrawEllipse(Gold, InkFine, new Point(108, 104), 2.2, 3.2);
        dc.DrawEllipse(Gold, InkFine, new Point(142, 104), 2.2, 3.2);
    }

    private static void DrawJackHead(DrawingContext dc, Brush garment)
    {
        dc.DrawGeometry(Ink, null, Path("M109,93 Q107,72 125,72 Q143,72 141,93 Q138,82 125,81 Q112,82 109,93 Z"));

        // Pillbox cap with a gold band, a brim and a swept feather.
        dc.DrawGeometry(Gold, InkFine, Path("M140,70 Q160,62 167,41 Q156,56 138,64 Z"));
        dc.DrawGeometry(garment, GoldTrim, Path("M108,79 L110,63 Q125,57 140,63 L142,79 Z"));
        dc.DrawRectangle(Gold, InkFine, new Rect(108.8, 71, 32.4, 4));
        dc.DrawRectangle(Gold, InkFine, new Rect(102, 78, 46, 3.5));
    }

    private static void DrawSword(DrawingContext dc)
    {
        const double x = 82;
        dc.DrawGeometry(Gold, InkFine, Polygon(x - 2.2, 142, x - 2.2, 104, x, 96, x + 2.2, 104, x + 2.2, 142));
        dc.DrawRectangle(Gold, InkFine, new Rect(x - 9, 140, 18, 4));
        dc.DrawRectangle(Ink, null, new Rect(x - 1.6, 144, 3.2, 12));
        dc.DrawEllipse(Gold, InkFine, new Point(x, 158), 2.8, 2.8);
    }

    private static void DrawSceptre(DrawingContext dc, Card card)
    {
        const double x = 168;
        dc.DrawRectangle(Gold, InkFine, new Rect(x - 1.8, 108, 3.6, 66));
        dc.DrawEllipse(Gold, InkFine, new Point(x, 104), 6, 6);
        dc.DrawGeometry(SuitInk(card.Suit), null, SuitShapes.Place(card.Suit, new Rect(x - 3.5, 100.5, 7, 7.5)));
    }

    private static void DrawStaff(DrawingContext dc)
    {
        const double x = 170;
        dc.DrawRectangle(Gold, InkFine, new Rect(x - 1.6, 98, 3.2, 76));
        dc.DrawGeometry(Gold, InkFine, Polygon(x, 80, x + 6, 92, x, 104, x - 6, 92));
        dc.DrawLine(InkFine, new Point(x - 6, 92), new Point(x + 6, 92));
    }

    private static Geometry ChamferedRect(Rect r, double c) => Polygon(
        r.Left + c, r.Top, r.Right - c, r.Top, r.Right, r.Top + c, r.Right, r.Bottom - c,
        r.Right - c, r.Bottom, r.Left + c, r.Bottom, r.Left, r.Bottom - c, r.Left, r.Top + c);

    private static Geometry Open(params Point[] points)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(points[0], isFilled: false, isClosed: false);
            ctx.PolyLineTo(points.Skip(1).ToList(), isStroked: true, isSmoothJoin: false);
        }
        geo.Freeze();
        return geo;
    }
}
