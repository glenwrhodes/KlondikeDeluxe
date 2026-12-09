using System.Windows;
using System.Windows.Media;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>
/// Showcase layout of the whole deck: one row per suit, Ace to King, with a
/// card back set apart at the end, vertically centred on the rows.
/// </summary>
public static class DeckSheet
{
    public static readonly Suit[] RowSuits = [Suit.Spades, Suit.Hearts, Suit.Clubs, Suit.Diamonds];
    public static readonly Rank[] Ranks = Enum.GetValues<Rank>();

    // Spacing in card widths (columns) and card heights (rows).
    private const double ColumnGap = 0.1, BackGap = 0.5, SideMargin = 0.5, RowGap = 0.1, MinTopMargin = 0.3;

    public static void Draw(DrawingContext dc, Size size)
    {
        for (int row = 0; row < RowSuits.Length; row++)
            for (int col = 0; col < Ranks.Length; col++)
                CardPainter.DrawFace(dc, new Card(Ranks[col], RowSuits[row]), CardRect(size, row, col));

        CardPainter.DrawBack(dc, BackRect(size));
    }

    public static Rect CardRect(Size size, int row, int col)
    {
        var (w, h, origin) = Grid(size);
        return new Rect(origin.X + col * w * (1 + ColumnGap), origin.Y + row * h * (1 + RowGap), w, h);
    }

    public static Rect BackRect(Size size)
    {
        var (w, h, origin) = Grid(size);
        double x = origin.X + 13 * w * (1 + ColumnGap) - w * ColumnGap + w * BackGap;
        double y = origin.Y + (BlockHeight(h) - h) / 2;
        return new Rect(x, y, w, h);
    }

    private static (double W, double H, Point Origin) Grid(Size size)
    {
        double widthUnits = 13 + 12 * ColumnGap + BackGap + 1 + 2 * SideMargin;
        double heightUnits = 4 + 3 * RowGap + 2 * MinTopMargin;
        double w = Math.Min(size.Width / widthUnits, size.Height / heightUnits * CardPainter.AspectRatio);
        double h = w / CardPainter.AspectRatio;

        double blockWidth = (widthUnits - 2 * SideMargin) * w;
        return (w, h, new Point((size.Width - blockWidth) / 2, (size.Height - BlockHeight(h)) / 2));
    }

    private static double BlockHeight(double h) => (4 + 3 * RowGap) * h;
}
