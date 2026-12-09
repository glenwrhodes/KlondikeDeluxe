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

    /// <summary>An uncovered card waits a moment after the drop, then turns over in this long.</summary>
    public const double FlipDelay = 0.12, FlipSeconds = 0.34;

    /// <summary>How long a card takes to turn over on its way from the stock to the waste (or the waste back to the stock).</summary>
    public const double DealSeconds = 0.32;

    /// <summary>Two presses this close together in time and place make a double-click.</summary>
    public const double DoubleClickSeconds = 0.5, DoubleClickSlop = 6;

    /// <summary>A card turning face up at the top of a column, starting at <see cref="StartsAt"/>.</summary>
    private sealed record CardFlip(int Column, Card Card, double StartsAt);

    /// <summary>
    /// A card travelling between stock and waste, turning over on the way: face up onto the
    /// waste when drawn, or face down into the stock when the waste is turned back over
    /// (that one card stands for the whole pile).
    /// </summary>
    private sealed record CardFlight(Card Card, PileKind To, double StartsAt);

    private GameState? _state;
    private readonly DragController _drag = new();
    private readonly List<CardFlip> _flips = new();
    private readonly List<CardFlight> _flights = new();
    private (double Time, Point At)? _lastPress;
    private bool _ticking;

    /// <summary>The position to show. Setting it redraws the table and drops any animation in progress.</summary>
    public GameState? State
    {
        get => _state;
        set
        {
            _state = value;
            _flips.Clear();
            _flights.Clear();
            InvalidateVisual();
        }
    }

    /// <summary>Animation time source. Real time by default; frame recording swaps in a manual clock.</summary>
    public IClock Clock { get; set; } = new SystemClock();

    /// <summary>True while a card is held, settling, turning over, or travelling between stock and waste.</summary>
    public bool IsAnimating
    {
        get
        {
            double now = Clock.Now;
            _flips.RemoveAll(f => now >= f.StartsAt + FlipSeconds);
            _flights.RemoveAll(f => now >= f.StartsAt + DealSeconds);
            return _drag.IsBusy(now) || _flips.Count > 0 || _flights.Count > 0;
        }
    }

    /// <summary>
    /// For offscreen recording: when set, everything that is not moving is rendered once
    /// into a bitmap at this pixel scale and reused every frame until it changes. Offscreen
    /// rendering is all done on the CPU, so redrawing the whole felt and every card each
    /// frame is slow. On screen the GPU redraws quickly, so the window leaves this off.
    /// </summary>
    public int? StaticLayerScale { get; set; }

    private BitmapSource? _staticLayer;
    private (GameState? State, long Hidden, Size Size, int Scale) _staticLayerKey;

    // ---- Input: the mouse handlers below and the frame scripts both call these. ----

    /// <summary>
    /// A press on the stock draws a card (or, once the stock is empty, turns the waste back
    /// over). A press on the waste card, a foundation card or a face-up tableau card picks it
    /// up. A second press on a top card soon after the first (a double-click) sends it up to
    /// a foundation if it fits one.
    /// </summary>
    public void PointerDown(Point p)
    {
        if (_state is null || _drag.IsHeld) return;
        double now = Clock.Now;
        var layout = new TableLayout(RenderSize);

        bool doubleClick = _lastPress is { } last && now - last.Time <= DoubleClickSeconds && (p - last.At).Length <= DoubleClickSlop;
        _lastPress = doubleClick ? null : (now, p);

        if (layout.StockRect.Contains(p))
        {
            ClickStock(now);
            return;
        }

        if (doubleClick && SendToFoundation(p, now, layout))
            return;

        if (_drag.Press(p, now, _state, layout))
        {
            // Grabbed mid-turn: it's in the hand now.
            if (_drag.Home.Kind == PileKind.Waste)
                _flights.RemoveAll(f => f.To == PileKind.Waste);
            else if (_drag.Home.Kind == PileKind.Tableau)
                _flips.RemoveAll(f => f.Column == _drag.Home.Index);
            Redraw();
        }
    }

    /// <summary>
    /// Double-click: if the top card of the waste or of a column is under <paramref name="p"/>
    /// and fits a foundation, it flies there. Returns true if it went.
    /// </summary>
    private bool SendToFoundation(Point p, double now, TableLayout layout)
    {
        var state = _state!;
        Pile? source = null;
        if (layout.WasteRect.Contains(p) && !state.Waste.IsEmpty)
            source = Pile.Waste;
        for (int col = 0; col < GameState.TableauColumns && source is null; col++)
        {
            var cards = state.Tableau[col];
            if (!cards.IsEmpty && cards[^1].FaceUp && layout.TableauCardRects(col, cards)[^1].Contains(p))
                source = Pile.Tableau(col);
        }
        if (source is not { } from) return false;

        var card = from.Kind == PileKind.Waste ? state.Waste[^1] : state.Tableau[from.Index][^1].Card;
        if (Rules.FoundationFor(state, card) is not int f) return false;
        var move = new Move(from, Pile.Foundation(f));
        if (!Rules.IsLegal(state, move)) return false;

        // The first click may have picked the card up and let it go: carry on from wherever it is now.
        var start = layout.TopCardRect(state, from);
        double lift = 0;
        if (_drag.IsActive && _drag.Home == from && _drag.Cards.Count == 1
            && _drag.Animate(now, Homes(layout, from, 1)) is { } moving)
            (start, lift) = (moving.Rects[0], moving.Lift);

        bool uncovers = Rules.Uncovers(state, move);
        _state = Rules.Apply(state, move);
        if (uncovers)
            _flips.Add(new CardFlip(from.Index, _state.Tableau[from.Index][^1].Card, now + DragController.SendSeconds * 0.5));
        if (from.Kind == PileKind.Waste)
            _flights.RemoveAll(fl => fl.To == PileKind.Waste);
        _drag.Send(card, start, lift, Pile.Foundation(f), now);
        Redraw();
        return true;
    }

    /// <summary>Where the top <paramref name="count"/> cards of a pile rest, bottom one first.</summary>
    private Rect[] Homes(TableLayout layout, Pile pile, int count) =>
        pile.Kind == PileKind.Tableau
            ? layout.TableauCardRects(pile.Index, _state!.Tableau[pile.Index]).TakeLast(count).ToArray()
            : [layout.TopCardRect(_state!, pile)];

    private void ClickStock(double now)
    {
        if (Rules.IsLegal(_state!, Move.Draw))
        {
            var card = _state!.Stock[^1];
            _state = Rules.Apply(_state, Move.Draw);
            _flights.Add(new CardFlight(card, PileKind.Waste, now));
        }
        else if (Rules.IsLegal(_state!, Move.Recycle(_state!.Waste.Count)))
        {
            var top = _state.Waste[^1];
            _state = Rules.Apply(_state, Move.Recycle(_state.Waste.Count));
            _flights.RemoveAll(f => f.To == PileKind.Waste);
            _flights.Add(new CardFlight(top, PileKind.Stock, now));
        }
        else return;
        Redraw();
    }

    public void PointerMove(Point p)
    {
        _drag.Move(p, Clock.Now);
        if (_drag.IsHeld) Redraw();
    }

    /// <summary>
    /// Let go of the held card or run. If it was dropped on another column or a foundation
    /// and the move is legal, the move is made and the cards settle there (turning over any
    /// card they uncovered); otherwise they slide back where they came from.
    /// </summary>
    public void PointerUp(Point p)
    {
        if (_state is null || !_drag.IsHeld) return;

        double now = Clock.Now;
        Pile source = _drag.Home, settle = source;
        var layout = new TableLayout(RenderSize);

        if (layout.DropTarget(_drag.CardRectAt(p), _state, _drag.Cards.Count) is { } target && target != source)
        {
            var move = new Move(source, target, _drag.Cards.Count);
            if (Rules.IsLegal(_state, move))
            {
                bool uncovers = Rules.Uncovers(_state, move);
                _state = Rules.Apply(_state, move);
                settle = target;
                if (uncovers)
                    _flips.Add(new CardFlip(source.Index, _state.Tableau[source.Index][^1].Card, now + FlipDelay));
            }
        }

        _drag.Release(p, now, settle);
        Redraw();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        PointerDown(e.GetPosition(this));
        if (_drag.IsHeld) CaptureMouse();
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
        if (!_ticking && IsVisible && IsAnimating)
        {
            _ticking = true;
            CompositionTarget.Rendering += OnFrame;
        }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        InvalidateVisual();
        if (!IsAnimating)
        {
            CompositionTarget.Rendering -= OnFrame;
            _ticking = false;
        }
    }

    // ---- Drawing ----

    /// <summary>
    /// Cards left out of the resting table because they are drawn moving on top of it:
    /// how many off the top of each column and of the waste, and whether the stock is hidden
    /// (while the turned-over waste travels back into it).
    /// </summary>
    private sealed class Hidden
    {
        public readonly int[] Columns = new int[GameState.TableauColumns];
        public readonly int[] Foundations = new int[GameState.FoundationCount];
        public int Waste;
        public bool Stock;

        public void Add(Pile pile, int count)
        {
            switch (pile.Kind)
            {
                case PileKind.Tableau: Columns[pile.Index] = Math.Max(Columns[pile.Index], count); break;
                case PileKind.Foundation: Foundations[pile.Index] += count; break;
                case PileKind.Waste: Waste += count; break;
                case PileKind.Stock: Stock = true; break;
            }
        }

        /// <summary>All of it in one number, for the cached layer's key.</summary>
        public long Packed()
        {
            long packed = 0;
            for (int col = 0; col < Columns.Length; col++)
                packed |= (long)Math.Min(Columns[col], 31) << (col * 5);
            packed |= (long)Math.Min(Waste, 63) << 35;
            if (Stock) packed |= 1L << 41;
            for (int f = 0; f < Foundations.Length; f++)
                packed |= (long)Math.Min(Foundations[f], 3) << (42 + f * 2);
            return packed;
        }
    }

    /// <summary>How many face-down cards to draw stacked under the top of the stock, to show its depth.</summary>
    private static int StockDepthLayers(int count) => Math.Min(3, (count + 7) / 8);

    protected override void OnRender(DrawingContext dc)
    {
        if (_state is null)
        {
            Felt.Draw(dc, new Rect(RenderSize));
            return;
        }

        double now = Clock.Now;
        var layout = new TableLayout(RenderSize);
        bool animating = IsAnimating; // also retires finished animations

        var hidden = new Hidden();
        (Rect[] Rects, double Lift)? moving = null;
        if (animating && _drag.IsActive)
        {
            moving = _drag.Animate(now, Homes(layout, _drag.Home, _drag.Cards.Count));
            if (moving is not null)
                hidden.Add(_drag.Home, _drag.Cards.Count);
        }

        // A flip only plays while its card is still the top of its column.
        _flips.RemoveAll(f => _state.Tableau[f.Column] is var c && (c.IsEmpty || c[^1].Card != f.Card));
        foreach (var flip in _flips)
            hidden.Add(Pile.Tableau(flip.Column), 1);

        foreach (var flight in _flights)
            hidden.Add(new Pile(flight.To), 1);

        if (StaticLayerScale is { } scale)
            dc.DrawImage(StaticLayer(layout, hidden, scale), new Rect(RenderSize));
        else
            DrawStatic(dc, layout, hidden);

        foreach (var flip in _flips)
        {
            var rect = layout.TableauCardRects(flip.Column, _state.Tableau[flip.Column])[^1];
            double t = (now - flip.StartsAt) / FlipSeconds;
            if (t <= 0) CardPainter.DrawBack(dc, rect);
            else DrawTurning(dc, flip.Card, rect, Easing.InOutSine(t), endsFaceUp: true);
        }

        foreach (var flight in _flights)
        {
            double e = Easing.InOutSine((now - flight.StartsAt) / DealSeconds);
            var (from, to) = flight.To == PileKind.Waste ? (layout.StockRect, layout.WasteRect) : (layout.WasteRect, layout.StockRect);
            var rect = new Rect(from.X + (to.X - from.X) * e, from.Y + (to.Y - from.Y) * e, from.Width, from.Height);
            DrawTurning(dc, flight.Card, rect, e, endsFaceUp: flight.To == PileKind.Waste);
        }

        if (moving is { } m)
            for (int i = 0; i < m.Rects.Length; i++)
                DrawLifted(dc, _drag.Cards[i], m.Rects[i], m.Lift);

        if (Rules.IsWon(_state) && !_drag.IsActive)
            DrawWinBanner(dc);
    }

    /// <summary>For now, a simple panel across the middle of the table: navy, gold-framed, "YOU WIN".</summary>
    private void DrawWinBanner(DrawingContext dc)
    {
        double w = RenderSize.Width, h = RenderSize.Height;
        var panel = new Rect(w * 0.3, h * 0.42, w * 0.4, h * 0.16);
        double edge = h * 0.004;
        dc.DrawRoundedRectangle(Deco.Solid(Color.FromArgb(0xF0, Deco.NavyColor.R, Deco.NavyColor.G, Deco.NavyColor.B)),
            new Pen(Deco.Gold, edge * 1.5), panel, edge * 3, edge * 3);
        var inner = panel;
        inner.Inflate(-edge * 4, -edge * 4);
        dc.DrawRoundedRectangle(null, new Pen(Deco.Gold, edge * 0.6), inner, edge * 2, edge * 2);

        const string Text = "YOU WIN";
        double size = panel.Height * 0.5;
        var bounds = Deco.Text(Text, Deco.LegendFace, size, out _).Bounds;
        Deco.DrawTrackedText(dc, Text, Deco.Gold, size, tracking: size * 0.18, centreX: panel.X + panel.Width / 2,
            top: panel.Y + panel.Height / 2 - (bounds.Top + bounds.Height / 2));
    }

    /// <summary>Felt and every resting card, leaving out the ones in <paramref name="hidden"/>.</summary>
    private void DrawStatic(DrawingContext dc, TableLayout layout, Hidden hidden)
    {
        Felt.Draw(dc, new Rect(RenderSize));
        DrawStock(dc, layout, hidden.Stock);
        DrawWaste(dc, layout, hidden.Waste);
        for (int i = 0; i < GameState.FoundationCount; i++)
            DrawPileTop(dc, layout.FoundationRect(i), _state!.Foundations[i], SlotKind.Foundation, hidden.Foundations[i]);
        for (int col = 0; col < GameState.TableauColumns; col++)
            DrawColumn(dc, layout, col, leaveOff: hidden.Columns[col]);
    }

    private BitmapSource StaticLayer(TableLayout layout, Hidden hidden, int scale)
    {
        var key = (_state, hidden.Packed(), RenderSize, scale);
        if (_staticLayer is null || _staticLayerKey != key)
        {
            var visual = new DrawingVisual();
            using (var ldc = visual.RenderOpen())
                DrawStatic(ldc, layout, hidden);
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
        var raised = Raise(rect, lift, widthFactor: 1);
        CardPainter.DrawLiftShadow(dc, raised, lift);
        CardPainter.DrawFace(dc, card, raised);
    }

    /// <summary>
    /// A card turning over: it lifts a little, narrows to an edge, then widens again showing
    /// its other side. <paramref name="e"/> runs 0..1 (already eased).
    /// </summary>
    private static void DrawTurning(DrawingContext dc, Card card, Rect rect, double e, bool endsFaceUp)
    {
        e = Easing.Clamp01(e);
        double turn = Math.Abs(Math.Cos(Math.PI * e));   // 1 flat, 0 edge-on
        double lift = 0.6 * Math.Sin(Math.PI * e);
        var r = Raise(rect, lift, widthFactor: Math.Max(turn, 0.02));
        CardPainter.DrawLiftShadow(dc, r, lift);
        if ((e >= 0.5) == endsFaceUp)
            CardPainter.DrawFace(dc, card, r);
        else
            CardPainter.DrawBack(dc, r);
    }

    private static Rect Raise(Rect rect, double lift, double widthFactor)
    {
        double grow = 1 + LiftScale * lift;
        double w = rect.Width * grow * widthFactor, h = rect.Height * grow;
        return new Rect(
            rect.X + (rect.Width - w) / 2,
            rect.Y + (rect.Height - h) / 2 - rect.Height * LiftRise * lift,
            w, h);
    }

    private void DrawStock(DrawingContext dc, TableLayout layout, bool hidden)
    {
        var slot = layout.StockRect;
        if (_state!.Stock.IsEmpty || hidden)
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

    private void DrawWaste(DrawingContext dc, TableLayout layout, int hidden) =>
        DrawPileTop(dc, layout.WasteRect, _state!.Waste, SlotKind.Waste, hidden);

    /// <summary>A face-up pile's top card, or the one beneath while the top few are on their way or in the hand.</summary>
    private static void DrawPileTop(DrawingContext dc, Rect slot, IReadOnlyList<Card> pile, SlotKind kind, int hidden)
    {
        int showing = pile.Count - hidden;
        if (showing <= 0)
            CardPainter.DrawSlot(dc, slot, kind);
        else
            CardPainter.DrawFace(dc, pile[showing - 1], slot);
    }

    private void DrawColumn(DrawingContext dc, TableLayout layout, int col, int leaveOff)
    {
        var cards = _state!.Tableau[col];
        int count = cards.Count - leaveOff;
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
