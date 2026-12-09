using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>
/// The game table. Draws everything itself in OnRender so the same element
/// renders identically in the window and offscreen (check and frames modes).
/// Mouse input and scripted input both arrive through <see cref="PointerDown"/>,
/// <see cref="PointerMove"/> and <see cref="PointerUp"/>.
/// </summary>
public sealed class TableView : FrameworkElement
{
    /// <summary>How much bigger a fully lifted card looks, and how far it rises (in card heights).</summary>
    private const double LiftScale = 0.05, LiftRise = 0.02;

    private GameState? _state;
    private readonly DragController _drag = new();
    private bool _ticking;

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

    /// <summary>Animation time source. Real time by default; frame recording swaps in a manual clock.</summary>
    public IClock Clock { get; set; } = new SystemClock();

    /// <summary>True while a card is held or sliding home.</summary>
    public bool IsAnimating => _drag.IsActive;

    /// <summary>
    /// For offscreen recording: when set, everything that is not moving is rendered once
    /// into a bitmap at this pixel scale and reused every frame until it changes. Offscreen
    /// rendering is all done on the CPU, so redrawing the whole felt and every card each
    /// frame is slow. On screen the GPU redraws quickly, so the window leaves this off.
    /// </summary>
    public int? StaticLayerScale { get; set; }

    private BitmapSource? _staticLayer;
    private (GameState? State, int HiddenColumn, Size Size, int Scale) _staticLayerKey;

    // ---- Input: the mouse handlers below and the frame scripts both call these. ----

    public void PointerDown(Point p)
    {
        if (_state is null) return;
        if (_drag.Press(p, Clock.Now, _state, new TableLayout(RenderSize)))
            Redraw();
    }

    public void PointerMove(Point p)
    {
        _drag.Move(p, Clock.Now);
        if (_drag.IsActive) Redraw();
    }

    public void PointerUp(Point p)
    {
        _drag.Release(p, Clock.Now);
        Redraw();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        PointerDown(e.GetPosition(this));
        if (_drag.IsActive) CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e) => PointerMove(e.GetPosition(this));

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        PointerUp(e.GetPosition(this));
        ReleaseMouseCapture();
        e.Handled = true;
    }

    /// <summary>If the mouse is taken away mid-drag (Alt+Tab, another window), let go of the card.</summary>
    protected override void OnLostMouseCapture(MouseEventArgs e) => PointerUp(e.GetPosition(this));

    /// <summary>
    /// Redraw now, and keep redrawing every screen frame while something is animating.
    /// Only on screen: offscreen renders are driven frame by frame by the recorder.
    /// </summary>
    private void Redraw()
    {
        InvalidateVisual();
        if (!_ticking && IsVisible && _drag.IsActive)
        {
            _ticking = true;
            CompositionTarget.Rendering += OnFrame;
        }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        InvalidateVisual();
        if (!_drag.IsActive)
        {
            CompositionTarget.Rendering -= OnFrame;
            _ticking = false;
        }
    }

    // ---- Drawing ----

    /// <summary>How many face-down cards to draw stacked under the top of the stock, to show its depth.</summary>
    private static int StockDepthLayers(int count) => Math.Min(3, (count + 7) / 8);

    protected override void OnRender(DrawingContext dc)
    {
        if (_state is null)
        {
            Felt.Draw(dc, new Rect(RenderSize));
            return;
        }

        var layout = new TableLayout(RenderSize);

        // Work out the moving card first: if its slide home just ended it goes back in its column.
        (Rect Rect, double Lift)? moving = null;
        if (_drag.IsActive)
        {
            int col = _drag.Column;
            var home = layout.TableauCardRects(col, _state.Tableau[col])[^1];
            moving = _drag.Animate(Clock.Now, home);
        }

        int hiddenColumn = moving is not null ? _drag.Column : -1;
        if (StaticLayerScale is { } scale)
            dc.DrawImage(StaticLayer(layout, hiddenColumn, scale), new Rect(RenderSize));
        else
            DrawStatic(dc, layout, hiddenColumn);

        if (moving is { } m && _drag.Card is { } card)
            DrawLifted(dc, card, m.Rect, m.Lift);
    }

    /// <summary>Felt and every resting card; the top card of <paramref name="hiddenColumn"/> is left out (it's in the air).</summary>
    private void DrawStatic(DrawingContext dc, TableLayout layout, int hiddenColumn)
    {
        Felt.Draw(dc, new Rect(RenderSize));
        DrawStock(dc, layout);
        DrawPileTop(dc, layout.WasteRect, _state!.Waste, SlotKind.Waste);
        for (int i = 0; i < GameState.FoundationCount; i++)
            DrawPileTop(dc, layout.FoundationRect(i), _state.Foundations[i], SlotKind.Foundation);
        for (int col = 0; col < GameState.TableauColumns; col++)
            DrawColumn(dc, layout, col, skipTop: col == hiddenColumn);
    }

    private BitmapSource StaticLayer(TableLayout layout, int hiddenColumn, int scale)
    {
        var key = (_state, hiddenColumn, RenderSize, scale);
        if (_staticLayer is null || _staticLayerKey != key)
        {
            var visual = new DrawingVisual();
            using (var ldc = visual.RenderOpen())
                DrawStatic(ldc, layout, hiddenColumn);
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(RenderSize.Width * scale), (int)Math.Ceiling(RenderSize.Height * scale),
                96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);
            bmp.Render(visual);
            bmp.Freeze();
            _staticLayer = bmp;
            _staticLayerKey = key;
        }
        return _staticLayer;
    }

    /// <summary>A card raised off the table: slightly larger, nudged up, casting a deeper shadow.</summary>
    private static void DrawLifted(DrawingContext dc, Card card, Rect rect, double lift)
    {
        double grow = 1 + LiftScale * lift;
        var raised = new Rect(
            rect.X - rect.Width * (grow - 1) / 2,
            rect.Y - rect.Height * (grow - 1) / 2 - rect.Height * LiftRise * lift,
            rect.Width * grow,
            rect.Height * grow);
        CardPainter.DrawLiftShadow(dc, raised, lift);
        CardPainter.DrawFace(dc, card, raised);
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

    private void DrawColumn(DrawingContext dc, TableLayout layout, int col, bool skipTop)
    {
        var cards = _state!.Tableau[col];
        int count = skipTop ? cards.Count - 1 : cards.Count;
        if (count == 0)
        {
            CardPainter.DrawSlot(dc, layout.TableauSlotRect(col), SlotKind.Tableau);
            return;
        }

        var rects = layout.TableauCardRects(col, cards);
        for (int i = 0; i < count; i++)
        {
            if (cards[i].FaceUp)
                CardPainter.DrawFace(dc, cards[i].Card, rects[i]);
            else
                CardPainter.DrawBack(dc, rects[i]);
        }
    }
}
