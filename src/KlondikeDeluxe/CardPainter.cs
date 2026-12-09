using System.Windows;
using System.Windows.Media;
using Klondike.Core;
using static KlondikeDeluxe.Deco;

namespace KlondikeDeluxe;

/// <summary>Which kind of empty pile an outline marks.</summary>
public enum SlotKind { Stock, Waste, Foundation, Tableau }

/// <summary>
/// Draws art-deco cards. Everything is laid out in a fixed 250 x 350 design
/// space and scaled to the target rectangle, so line weights and detail stay in
/// proportion at any size.
/// </summary>
public static class CardPainter
{
    public const double DesignWidth = 250;
    public const double DesignHeight = 350;
    public const double AspectRatio = DesignWidth / DesignHeight;
    public const double CornerRadius = 13;
    public static readonly Rect CardBounds = new(0, 0, DesignWidth, DesignHeight);
    public static readonly Point Centre = new(DesignWidth / 2, DesignHeight / 2);

    // Corner index: the frame steps around this notch in each corner.
    private const double NotchWidth = 34, NotchHeight = 72, NotchChamfer = 7;

    private const double MedallionRadius = 84;

    // Pip grid for 2-10: three columns, rows from the top pip line to the bottom one.
    private const double PipColumnGap = 47, PipTop = 70, PipBottom = 280;
    private static readonly Size PipSize = new(40, 44);

    /// <summary>Pip positions for each rank: column (-1 left, 0 centre, 1 right) and row (0 top .. 1 bottom).</summary>
    private static readonly Dictionary<Rank, (int Col, double Row)[]> PipLayouts = new()
    {
        [Rank.Two] = [(0, 0), (0, 1)],
        [Rank.Three] = [(0, 0), (0, 0.5), (0, 1)],
        [Rank.Four] = [(-1, 0), (1, 0), (-1, 1), (1, 1)],
        [Rank.Five] = [(-1, 0), (1, 0), (0, 0.5), (-1, 1), (1, 1)],
        [Rank.Six] = [(-1, 0), (1, 0), (-1, 0.5), (1, 0.5), (-1, 1), (1, 1)],
        [Rank.Seven] = [(-1, 0), (1, 0), (0, 0.25), (-1, 0.5), (1, 0.5), (-1, 1), (1, 1)],
        [Rank.Eight] = [(-1, 0), (1, 0), (0, 0.25), (-1, 0.5), (1, 0.5), (0, 0.75), (-1, 1), (1, 1)],
        [Rank.Nine] = [(-1, 0), (1, 0), (-1, 1 / 3.0), (1, 1 / 3.0), (0, 0.5), (-1, 2 / 3.0), (1, 2 / 3.0), (-1, 1), (1, 1)],
        [Rank.Ten] = [(-1, 0), (1, 0), (0, 1 / 6.0), (-1, 1 / 3.0), (1, 1 / 3.0), (-1, 2 / 3.0), (1, 2 / 3.0), (0, 5 / 6.0), (-1, 1), (1, 1)],
    };

    /// <summary>A card rectangle of the right shape and the given height, centred on <paramref name="centre"/>.</summary>
    public static Rect CardRect(Point centre, double height)
    {
        double width = height * AspectRatio;
        return new Rect(centre.X - width / 2, centre.Y - height / 2, width, height);
    }

    /// <summary>Maps a point in the 250 x 350 design space onto a drawn card.</summary>
    public static Point DesignToTarget(Rect target, Point design) =>
        new(target.X + design.X * target.Width / DesignWidth, target.Y + design.Y * target.Height / DesignHeight);

    /// <summary>Centre of a pip on a 2-10 card, in design space (exposed for checks).</summary>
    public static Point PipCentre(int col, double row) =>
        new(Centre.X + col * PipColumnGap, PipTop + row * (PipBottom - PipTop));

    // Each face, the back and each slot outline is drawn once into a frozen Drawing in
    // design space, then reused at any position and size. This keeps redraws cheap
    // enough to animate the whole table at 60 fps.
    private static readonly Dictionary<Card, Drawing> FaceCache = new();
    private static readonly Dictionary<SlotKind, Drawing> SlotCache = new();
    private static readonly Lazy<Drawing> BackDrawing = new(() => Record(dc =>
    {
        DrawShadow(dc);
        CardBackPainter.Draw(dc);
    }));

    public static void DrawFace(DrawingContext dc, Card card, Rect target)
    {
        if (!FaceCache.TryGetValue(card, out var drawing))
            FaceCache[card] = drawing = Record(d => PaintFace(d, card));
        DrawInDesignSpace(dc, drawing, target);
    }

    public static void DrawBack(DrawingContext dc, Rect target) => DrawInDesignSpace(dc, BackDrawing.Value, target);

    public static void DrawSlot(DrawingContext dc, Rect target, SlotKind kind)
    {
        if (!SlotCache.TryGetValue(kind, out var drawing))
            SlotCache[kind] = drawing = Record(d => PaintSlot(d, kind));
        DrawInDesignSpace(dc, drawing, target);
    }

    /// <summary>
    /// The deeper, wider shadow a card casts when lifted off the table.
    /// <paramref name="lift"/> runs from 0 (on the table) to 1 (fully raised).
    /// </summary>
    public static void DrawLiftShadow(DrawingContext dc, Rect target, double lift)
    {
        if (lift <= 0) return;
        PushDesignSpace(dc, target);
        for (int i = 8; i >= 1; i--)
        {
            var r = CardBounds;
            r.Offset(4 + 9 * lift, 7 + 18 * lift);
            r.Inflate(i * (1.5 + 2.5 * lift), i * (1.5 + 2.5 * lift));
            dc.PushOpacity(lift);
            dc.DrawRoundedRectangle(Shade, null, r, CornerRadius + i * 2, CornerRadius + i * 2);
            dc.Pop();
        }
        dc.Pop();
    }

    private static void DrawInDesignSpace(DrawingContext dc, Drawing drawing, Rect target)
    {
        PushDesignSpace(dc, target);
        dc.DrawDrawing(drawing);
        dc.Pop();
    }

    private static Drawing Record(Action<DrawingContext> paint)
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
            paint(dc);
        group.Freeze();
        return group;
    }

    private static void PaintFace(DrawingContext dc, Card card)
    {
        DrawShadow(dc);
        dc.DrawRoundedRectangle(Ivory, EdgePen, CardBounds, CornerRadius, CornerRadius);
        DrawFrame(dc);
        DrawIndex(dc, card);
        dc.PushTransform(new RotateTransform(180, Centre.X, Centre.Y));
        DrawIndex(dc, card);
        dc.Pop();

        switch (card.Rank)
        {
            case Rank.Ace: DrawAce(dc, card.Suit); break;
            case Rank.Jack or Rank.Queen or Rank.King: CourtPainter.Draw(dc, card); break;
            default: DrawPips(dc, card); break;
        }
    }

    private static readonly Brush SlotFill = Solid(Color.FromArgb(0x26, 0x00, 0x14, 0x08));
    private static readonly Pen SlotEdge = Frozen(new Pen(Gold, 2.2));

    /// <summary>
    /// Outline of an empty pile: a darker inset in the felt with a soft gold rule.
    /// Foundations also carry a faint sunburst ring, echoing the aces that start them.
    /// </summary>
    private static void PaintSlot(DrawingContext dc, SlotKind kind)
    {
        var bounds = CardBounds;
        bounds.Inflate(-2, -2);
        dc.DrawRoundedRectangle(SlotFill, null, bounds, CornerRadius, CornerRadius);
        dc.PushOpacity(0.55);
        dc.DrawRoundedRectangle(null, SlotEdge, bounds, CornerRadius, CornerRadius);
        dc.DrawGeometry(null, GoldLight, NotchedFrame(new Rect(14, 14, 222, 322)));
        dc.Pop();

        if (kind == SlotKind.Foundation)
        {
            dc.PushOpacity(0.22);
            dc.DrawGeometry(Gold, null, Sunburst(Centre, 62, rays: 36));
            dc.Pop();
            dc.PushOpacity(0.5);
            dc.DrawEllipse(null, GoldHeavy, Centre, 64, 64);
            dc.DrawEllipse(null, GoldLight, Centre, 70, 70);
            dc.Pop();
        }
    }

    /// <summary>
    /// Maps the design space onto <paramref name="target"/>. Width and height scale separately,
    /// so a narrowed rectangle draws a card seen edge-on while it turns over.
    /// </summary>
    private static void PushDesignSpace(DrawingContext dc, Rect target) =>
        dc.PushTransform(new MatrixTransform(target.Width / DesignWidth, 0, 0, target.Height / DesignHeight, target.X, target.Y));

    /// <summary>Soft drop shadow: stacked translucent rounded rects, offset down and right.</summary>
    private static void DrawShadow(DrawingContext dc)
    {
        for (int i = 6; i >= 1; i--)
        {
            var r = CardBounds;
            r.Offset(2.5, 5);
            r.Inflate(i * 1.3, i * 1.3);
            dc.DrawRoundedRectangle(Shade, null, r, CornerRadius + i, CornerRadius + i);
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
        return Polygon(
            l + w, t, rt - w, t,
            rt - w, t + h - c, rt - w + c, t + h, rt, t + h,
            rt, b - h, rt - w + c, b - h, rt - w, b - h + c,
            rt - w, b, l + w, b,
            l + w, b - h + c, l + w - c, b - h, l, b - h,
            l, t + h, l + w - c, t + h, l + w, t + h - c);
    }

    /// <summary>Rank and small suit pip in the top-left notch.</summary>
    private static void DrawIndex(DrawingContext dc, Card card)
    {
        const double centreX = 26, maxWidth = 30;
        var ink = SuitInk(card.Suit);
        var rank = Text(card.RankLabel, IndexFace, 36, out _);
        var rb = rank.Bounds;
        double squeeze = Math.Min(1, maxWidth / rb.Width); // "10" is squeezed to fit the notch
        dc.PushTransform(new MatrixTransform(squeeze, 0, 0, 1,
            centreX - (rb.Left + rb.Width / 2) * squeeze, 17 - rb.Top));
        dc.DrawGeometry(ink, null, rank);
        dc.Pop();

        dc.DrawGeometry(ink, null, SuitShapes.Place(card.Suit, new Rect(centreX - 9.5, 52, 19, 20)));
    }

    /// <summary>
    /// Ace centrepiece: gold sunburst in a double ring, large inlaid pip and skyscraper rules.
    /// The ace of spades also carries the maker's legend, so its medallion sits a little higher.
    /// </summary>
    private static void DrawAce(DrawingContext dc, Suit suit)
    {
        bool legend = suit == Suit.Spades;
        var c = new Point(Centre.X, legend ? 168 : Centre.Y);
        double r = MedallionRadius;

        // Skyscraper rules: three gold verticals out from the medallion, the centre one longest.
        foreach (var (dx, inset) in new[] { (-7.0, 10.0), (0.0, 0.0), (7.0, 10.0) })
        {
            dc.DrawLine(GoldLight, new Point(c.X + dx, 15 + inset), new Point(c.X + dx, c.Y - r - 5));
            double bottom = legend ? 285 - inset / 2 : 335 - inset;
            dc.DrawLine(GoldLight, new Point(c.X + dx, c.Y + r + 5), new Point(c.X + dx, bottom));
        }

        dc.DrawEllipse(SunburstTint, null, c, r, r);
        dc.PushOpacity(0.55);
        dc.DrawGeometry(Gold, null, Sunburst(c, r - 2, rays: 48));
        dc.Pop();
        dc.DrawEllipse(null, GoldHeavy, c, r, r);
        dc.DrawEllipse(null, GoldLight, c, r + 5, r + 5);

        // Ivory disc so the pip reads cleanly over the rays.
        dc.DrawEllipse(Ivory, GoldLight, c, r * 0.68, r * 0.68);

        var pip = new Rect(c.X - 44, c.Y - 49, 88, 96);
        DrawInlaidPip(dc, suit, pip);

        if (legend)
            DrawTrackedText(dc, "KLONDIKE DELUXE", Gold, 8.5, tracking: 2.6, centreX: c.X, top: 291);
    }

    /// <summary>A large pip with a gold inlay line following the outline of its body (never across a stem).</summary>
    public static void DrawInlaidPip(DrawingContext dc, Suit suit, Rect pip)
    {
        dc.DrawGeometry(SuitInk(suit), null, SuitShapes.Place(suit, pip));

        var inlay = pip;
        inlay.Inflate(-pip.Width * 0.1, -pip.Height * 0.1);
        if (SuitShapes.HasStem(suit))
        {
            inlay.Offset(0, -pip.Height * 0.02);
            var body = new RectangleGeometry(new Rect(inlay.X - 2, inlay.Y - 2, inlay.Width + 4, inlay.Height * 0.78 + 2));
            var stemGap = new RectangleGeometry(new Rect(inlay.X + inlay.Width * 0.4, inlay.Y + inlay.Height * 0.66, inlay.Width * 0.2, inlay.Height));
            dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, body, stemGap));
            dc.DrawGeometry(null, GoldLight, SuitShapes.Place(suit, inlay));
            dc.Pop();
        }
        else
        {
            dc.DrawGeometry(null, GoldLight, SuitShapes.Place(suit, inlay));
        }
    }

    /// <summary>2-10: classic pip grid (lower pips upside down) with small gold fans top and bottom.</summary>
    private static void DrawPips(DrawingContext dc, Card card)
    {
        for (int end = 0; end < 2; end++)
        {
            dc.PushTransform(new RotateTransform(end * 180, Centre.X, Centre.Y));
            dc.PushOpacity(0.7);
            dc.DrawGeometry(Gold, null, Sunburst(new Point(Centre.X, 14.5), 19, rays: 9, fromAngle: 0, toAngle: Math.PI, fill: 0.5));
            dc.Pop();
            dc.Pop();
        }

        var ink = SuitInk(card.Suit);
        foreach (var (col, row) in PipLayouts[card.Rank])
        {
            var c = PipCentre(col, row);
            var box = new Rect(c.X - PipSize.Width / 2, c.Y - PipSize.Height / 2, PipSize.Width, PipSize.Height);
            bool upsideDown = row > 0.5;
            if (upsideDown) dc.PushTransform(new RotateTransform(180, c.X, c.Y));
            dc.DrawGeometry(ink, null, SuitShapes.Place(card.Suit, box));
            if (upsideDown) dc.Pop();
        }
    }
}
