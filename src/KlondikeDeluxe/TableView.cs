using System.Windows;
using System.Windows.Media;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>
/// The game table. Draws everything itself in OnRender so the same element
/// renders identically in the window and offscreen (check and frames modes).
/// </summary>
public sealed class TableView : FrameworkElement
{
    private GameState? _state;

    /// <summary>The position to show. Setting it redraws the table.</summary>
    public GameState? State
    {
        get => _state;
        set
        {
            _state = value;
            InvalidateVisual();
        }
    }

    /// <summary>How many face-down cards to draw stacked under the top of the stock, to show its depth.</summary>
    private static int StockDepthLayers(int count) => Math.Min(3, (count + 7) / 8);

    protected override void OnRender(DrawingContext dc)
    {
        Felt.Draw(dc, new Rect(RenderSize));
        if (_state is null) return;

        var layout = new TableLayout(RenderSize);
        DrawStock(dc, layout);
        DrawPileTop(dc, layout.WasteRect, _state.Waste, SlotKind.Waste);
        for (int i = 0; i < GameState.FoundationCount; i++)
            DrawPileTop(dc, layout.FoundationRect(i), _state.Foundations[i], SlotKind.Foundation);
        for (int col = 0; col < GameState.TableauColumns; col++)
            DrawColumn(dc, layout, col);
    }

    private void DrawStock(DrawingContext dc, TableLayout layout)
    {
        var slot = layout.StockRect;
        if (_state!.Stock.IsEmpty)
        {
            CardPainter.DrawSlot(dc, slot, SlotKind.Stock);
            return;
        }

        // Cards underneath peek out down and to the right, so the pile reads as a stack.
        double step = layout.CardWidth * 0.018;
        for (int layer = StockDepthLayers(_state.Stock.Count); layer >= 1; layer--)
        {
            var r = slot;
            r.Offset(layer * step, layer * step);
            CardPainter.DrawBack(dc, r);
        }
        CardPainter.DrawBack(dc, slot);
    }

    private static void DrawPileTop(DrawingContext dc, Rect slot, IReadOnlyList<Card> pile, SlotKind kind)
    {
        if (pile.Count == 0)
            CardPainter.DrawSlot(dc, slot, kind);
        else
            CardPainter.DrawFace(dc, pile[^1], slot);
    }

    private void DrawColumn(DrawingContext dc, TableLayout layout, int col)
    {
        var cards = _state!.Tableau[col];
        if (cards.IsEmpty)
        {
            CardPainter.DrawSlot(dc, layout.TableauSlotRect(col), SlotKind.Tableau);
            return;
        }

        var rects = layout.TableauCardRects(col, cards);
        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i].FaceUp)
                CardPainter.DrawFace(dc, cards[i].Card, rects[i]);
            else
                CardPainter.DrawBack(dc, rects[i]);
        }
    }
}
