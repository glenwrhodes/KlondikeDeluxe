using System.Windows;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>
/// Where every pile goes on a table of a given size. Classic Klondike arrangement:
/// stock, waste, a gap, then four foundations across the top; seven tableau columns below.
/// </summary>
public sealed class TableLayout
{
    // Proportions of the table and of a card.
    private const double CardHeightOfTable = 0.21;   // card height as a share of table height
    private const double MaxBoardWidth = 0.8;        // board never wider than this share of the table
    private const double ColumnGap = 0.22;           // gap between columns, in card widths
    private const double TopMargin = 0.045;          // of table height
    private const double RowGap = 0.065;             // between top row and tableau, of table height
    private const double BottomMargin = 0.03;        // of table height
    private const double FaceDownFan = 0.1;          // vertical step after a face-down card, in card heights
    private const double FaceUpFan = 0.25;           // ... after a face-up card: enough to show the corner index

    public Size TableSize { get; }
    public double CardWidth { get; }
    public double CardHeight { get; }
    private readonly double _left, _pitch, _topY, _tableauY;

    public TableLayout(Size tableSize)
    {
        TableSize = tableSize;
        double widthUnits = GameState.TableauColumns + (GameState.TableauColumns - 1) * ColumnGap;
        CardWidth = Math.Min(tableSize.Height * CardHeightOfTable * CardPainter.AspectRatio,
                             tableSize.Width * MaxBoardWidth / widthUnits);
        CardHeight = CardWidth / CardPainter.AspectRatio;

        _pitch = CardWidth * (1 + ColumnGap);
        _left = (tableSize.Width - widthUnits * CardWidth) / 2;
        _topY = tableSize.Height * TopMargin;
        _tableauY = _topY + CardHeight + tableSize.Height * RowGap;
    }

    /// <summary>
    /// A button in the right-hand margin, level with the top row of cards. Slot 0 is the
    /// top one; later buttons stack below it.
    /// </summary>
    public Rect ButtonRect(int slot)
    {
        double boardRight = TableSize.Width - _left;
        double width = Math.Min(CardWidth * 1.35, _left * 0.84);
        double height = Math.Min(CardWidth * 0.5, width * 0.4);
        return new Rect(boardRight + (_left - width) / 2, _topY + slot * height * 1.3, width, height);
    }

    public Rect UndoButtonRect => ButtonRect(0);
    public Rect HintButtonRect => ButtonRect(1);
    public Rect AutoButtonRect => ButtonRect(2);
    public Rect NewButtonRect => ButtonRect(3);
    public Rect StatsButtonRect => ButtonRect(4);

    /// <summary>The statistics panel (and, after a win, the YOU WIN panel): over the middle of the table.</summary>
    public Rect StatsPanelRect => new(TableSize.Width * 0.3, TableSize.Height * 0.16, TableSize.Width * 0.4, TableSize.Height * 0.62);

    /// <summary>
    /// The status panel (game number, moves, time): in the left-hand margin, mirroring the
    /// buttons on the right, as wide as a button and as tall as a card.
    /// </summary>
    public Rect StatusRect
    {
        get
        {
            double width = ButtonRect(0).Width;
            return new Rect((_left - width) / 2, _topY, width, CardHeight);
        }
    }

    /// <summary>A plaque for short messages ("NO MOVES LEFT"), centred low on the table.</summary>
    public Rect MessageRect
    {
        get
        {
            double width = CardWidth * 4.2, height = CardWidth * 0.55;
            return new Rect((TableSize.Width - width) / 2, TableSize.Height * 0.86 - height / 2, width, height);
        }
    }

    public Rect StockRect => SlotAt(0, _topY);
    public Rect WasteRect => SlotAt(1, _topY);
    public Rect FoundationRect(int index) => SlotAt(3 + index, _topY);
    public Rect TableauSlotRect(int column) => SlotAt(column, _tableauY);

    /// <summary>
    /// Rectangle of each card in a tableau column, top to bottom. Face-down cards fan less
    /// than face-up ones; if a long column would run off the table, the fan is squeezed.
    /// </summary>
    public IReadOnlyList<Rect> TableauCardRects(int column, IReadOnlyList<TableauCard> cards)
    {
        var steps = new double[cards.Count];
        for (int i = 0; i + 1 < cards.Count; i++)
            steps[i] = CardHeight * (cards[i].FaceUp ? FaceUpFan : FaceDownFan);

        double room = TableSize.Height * (1 - BottomMargin) - _tableauY - CardHeight;
        double needed = steps.Sum();
        double squeeze = needed > room && needed > 0 ? room / needed : 1;

        var slot = TableauSlotRect(column);
        var rects = new Rect[cards.Count];
        double y = slot.Y;
        for (int i = 0; i < cards.Count; i++)
        {
            rects[i] = new Rect(slot.X, y, CardWidth, CardHeight);
            y += steps[i] * squeeze;
        }
        return rects;
    }

    /// <summary>
    /// The pile a dropped card is aimed at: the column or foundation it overlaps most
    /// (counting the pile it came from, so letting go near home means "no move"). Runs of
    /// more than one card only aim at columns. Null if it overlaps nothing.
    /// </summary>
    public Pile? DropTarget(Rect dropped, GameState state, int cardCount)
    {
        Pile? best = null;
        double bestArea = 0;
        void Consider(Pile pile, Rect area)
        {
            area.Intersect(dropped);
            double overlap = area.IsEmpty ? 0 : area.Width * area.Height;
            if (overlap > bestArea)
            {
                bestArea = overlap;
                best = pile;
            }
        }

        for (int col = 0; col < GameState.TableauColumns; col++)
        {
            var cards = state.Tableau[col];
            var area = TableauSlotRect(col);
            if (cards.Count > 0)
                area.Union(TableauCardRects(col, cards)[^1]);
            Consider(Pile.Tableau(col), area);
        }

        if (cardCount == 1)
            for (int f = 0; f < GameState.FoundationCount; f++)
                Consider(Pile.Foundation(f), FoundationRect(f));

        return best;
    }

    /// <summary>Where the top card of a pile lies (for a column, its top card; for an empty one, its slot).</summary>
    public Rect TopCardRect(GameState state, Pile pile) => pile.Kind switch
    {
        PileKind.Stock => StockRect,
        PileKind.Waste => WasteRect,
        PileKind.Foundation => FoundationRect(pile.Index),
        _ => state.Tableau[pile.Index].IsEmpty ? TableauSlotRect(pile.Index) : TableauCardRects(pile.Index, state.Tableau[pile.Index])[^1],
    };

    private Rect SlotAt(int column, double y) => new(_left + column * _pitch, y, CardWidth, CardHeight);
}
