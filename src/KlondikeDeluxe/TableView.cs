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

    /// <summary>How long a button stays lit after it is pressed.</summary>
    public const double ButtonFlashSeconds = 0.25;

    /// <summary>How long a hint glows (or "no moves left" shows), unless a card is touched first.</summary>
    public const double HintSeconds = 2.4;

    /// <summary>
    /// Auto-complete: a short wait after AUTO is pressed, how long each card takes to fly up,
    /// and the gap between one card leaving and the next (or a draw from the stock).
    /// </summary>
    public const double AutoStartDelay = 0.15, AutoFlySeconds = 0.42, AutoUpGap = 0.11, AutoDrawGap = 0.16;

    /// <summary>How long after the winning card lands the cascade begins.</summary>
    public const double CascadePause = 0.5;

    private CascadePlayer? _cascade;

    /// <summary>Picks the next deal's number once a game is won and the player clicks for another. Random unless set.</summary>
    public Func<GameState, int> NextSeed { get; set; } = _ => Random.Shared.Next(1, 1_000_000);

    /// <summary>Raised when a new game is dealt (the NEW button, F2, or a click after a win).</summary>
    public event Action<GameState>? NewGameDealt;

    // The game clock: it starts with the first move and stops when the game is won.
    private double? _startedAt, _stoppedAt;
    private double _newFlashAt = double.NegativeInfinity;

    /// <summary>The move counter shown in the status panel: every move made, and every one taken back.</summary>
    public int MovesMade => _history?.MovesMade ?? 0;

    /// <summary>Seconds played so far: from the first move until the game is won.</summary>
    public double ElapsedSeconds => _startedAt is { } start ? (_stoppedAt ?? Clock.Now) - start : 0;

    /// <summary>True while the game clock is counting (the window redraws the panel as it ticks).</summary>
    public bool ClockRunning => _startedAt is not null && _stoppedAt is null;

    /// <summary>
    /// Give up on this game and deal another (the NEW button, or F2). Not while auto-complete
    /// is sending cards up or a card is in the hand. Returns true if a new game was dealt.
    /// </summary>
    public bool NewGame()
    {
        if (_state is null || _drag.IsHeld || IsAutoCompleting) return false;
        DealNewGame();
        _newFlashAt = Clock.Now;
        Redraw();
        return true;
    }

    /// <summary>
    /// Where wins and losses are recorded. In memory unless set: only the window gives it the
    /// player's own file, so recordings and checks can never change the player's statistics.
    /// </summary>
    public IStatsStore Stats { get; set; } = new MemoryStatsStore();

    // The win recorded for this game, and the statistics from before it (put back if the winning move is undone).
    private (Statistics Before, Statistics After)? _winRecord;
    private bool _lossRecorded;
    private bool _statsOpen;
    private Statistics _panelStats = Statistics.Empty;
    private double _statsFlashAt = double.NegativeInfinity;

    /// <summary>True while the STATS panel is open (a click anywhere closes it).</summary>
    public bool StatsShowing => _statsOpen;

    /// <summary>
    /// This game is being given up (a new deal, or closing the game): if a move was made in it
    /// and it isn't won, it counts as a loss. Returns true if a loss was recorded.
    /// </summary>
    public bool AbandonGame()
    {
        if (_history is not { MovesMade: > 0 } || _winRecord is not null || _lossRecorded || Rules.IsWon(_state!)) return false;
        Stats.Save(Stats.Load().WithLoss());
        _lossRecorded = true;
        return true;
    }

    /// <summary>Open the STATS panel: games played and won, win rate, streaks, best time and fewest moves.</summary>
    public bool ShowStats()
    {
        if (_state is null || _drag.IsHeld || IsAutoCompleting || _cascade is not null) return false;
        _panelStats = Stats.Load();
        _statsOpen = true;
        _statsFlashAt = Clock.Now;
        _hintAt = double.NegativeInfinity;
        Redraw();
        return true;
    }

    /// <summary>
    /// Carry on a game already under way from <paramref name="state"/>, with
    /// <paramref name="movesMade"/> moves and <paramref name="secondsPlayed"/> on the clock
    /// so far (for recordings that start partway through a game). The moves before it can't be undone.
    /// </summary>
    public void StartFrom(GameState state, int movesMade, double secondsPlayed)
    {
        State = state;
        _history = new GameHistory(state, movesMade);
        if (movesMade > 0) _startedAt = Clock.Now - secondsPlayed;
    }

    /// <summary>When the win cascade starts and ends on <see cref="Clock"/>; null until the game is won.</summary>
    public double? CascadeStartsAt => _cascade?.StartsAt;
    public double? CascadeEndsAt => _cascade?.EndsAt;

    /// <summary>Where the last cascading card was last seen whole on the table (for --check). Null until the game is won.</summary>
    public Rect? LastCascadeCopy => _cascade?.LastCopyOnTable();

    private bool CascadeStarted => _cascade is not null && Clock.Now >= _cascade.StartsAt;

    /// <summary>Deal the next game (after a win): a fresh table, a fresh history.</summary>
    private void DealNewGame()
    {
        AbandonGame();
        State = GameState.Deal(NextSeed(_state!));
        NewGameDealt?.Invoke(_state!);
    }

    /// <summary>A card flying up to a foundation during auto-complete, from where it lay.</summary>
    private sealed record AutoFlyer(Card Card, Rect From, int Foundation, double StartsAt);

    private readonly Queue<(Move Move, double At)> _autoQueue = new();
    private readonly List<AutoFlyer> _autoFlyers = new();
    private double _autoFlashAt = double.NegativeInfinity, _autoOfferedAt = double.NegativeInfinity;

    /// <summary>
    /// When each auto-complete move starts, in seconds after the first, and when the last one
    /// has finished. Cards go up one after another, overlapping; a draw waits for its card to
    /// land on the waste before that card goes up, and turning the waste over waits to land too.
    /// </summary>
    public static (double[] Starts, double Ends) AutoSchedule(IReadOnlyList<Move> moves)
    {
        var starts = new double[moves.Count];
        double t = 0, ends = 0;
        for (int i = 0; i < moves.Count; i++)
        {
            starts[i] = t;
            var move = moves[i];
            bool fromStock = move == Move.Draw, recycle = move.To.Kind == PileKind.Stock;
            ends = t + (fromStock || recycle ? DealSeconds : AutoFlySeconds);
            bool nextFromWaste = i + 1 < moves.Count && moves[i + 1].From.Kind == PileKind.Waste && moves[i + 1].To.Kind != PileKind.Stock;
            t += recycle || (fromStock && nextFromWaste) ? DealSeconds + 0.02
               : fromStock ? AutoDrawGap
               : AutoUpGap;
        }
        return (starts, ends);
    }

    /// <summary>
    /// A card in a column turning over, starting at <see cref="StartsAt"/>: face up when it is
    /// uncovered, face down again when that move is undone. <see cref="Depth"/> is how many
    /// cards lie on top of it (0 for the top card).
    /// </summary>
    private sealed record CardFlip(int Column, Card Card, double StartsAt, bool FaceUp = true, int Depth = 0);

    /// <summary>
    /// A card travelling between stock and waste, turning over on the way: face up onto the
    /// waste when drawn, face down into the stock when the waste is turned back over or a draw
    /// is undone. When <see cref="WholePile"/> is set, the card stands for the whole pile it
    /// lands on, which stays hidden until it arrives (turning the waste back over, or undoing that).
    /// </summary>
    private sealed record CardFlight(Card Card, PileKind To, double StartsAt, bool WholePile = false);

    private GameState? _state;
    private GameHistory? _history;
    private readonly DragController _drag = new();
    private readonly List<CardFlip> _flips = new();
    private readonly List<CardFlight> _flights = new();
    private (double Time, Point At)? _lastPress;
    private double _undoFlashAt = double.NegativeInfinity, _hintFlashAt = double.NegativeInfinity;
    private Move? _hint;
    private double _hintAt = double.NegativeInfinity;
    private bool _ticking;

    /// <summary>
    /// The position to show. Setting it starts a new game from that position: it redraws the
    /// table, forgets the moves that led here and drops any animation in progress.
    /// </summary>
    public GameState? State
    {
        get
        {
            AdvanceAuto(Clock.Now);   // auto-complete moves that are due have been made
            return _state;
        }
        set
        {
            _state = value;
            _history = value is null ? null : new GameHistory(value);
            _drag.Stop();
            _flips.Clear();
            _flights.Clear();
            _autoQueue.Clear();
            _autoFlyers.Clear();
            _cascade = null;
            _hintAt = double.NegativeInfinity;
            _startedAt = _stoppedAt = null;
            _winRecord = null;
            _lossRecorded = false;
            _statsOpen = false;
            _autoOfferedAt = value is not null && AutoComplete.CanFinish(value) ? Clock.Now : double.NegativeInfinity;
            InvalidateVisual();
        }
    }

    /// <summary>True while auto-complete is sending cards up (the table takes no input then).</summary>
    public bool IsAutoCompleting
    {
        get
        {
            AdvanceAuto(Clock.Now);
            return _autoQueue.Count > 0;
        }
    }

    /// <summary>Every tableau card is face up, so AUTO can finish the game.</summary>
    public bool CanAutoComplete => _state is not null && !IsAutoCompleting && AutoComplete.CanFinish(_state);

    /// <summary>
    /// Finish the game: every remaining card flies up to its foundation, lowest first, one
    /// after another, with draws from the stock as needed. Returns true if it started.
    /// </summary>
    public bool StartAutoComplete()
    {
        if (!CanAutoComplete || _drag.IsHeld) return false;
        double now = Clock.Now;
        _drag.Stop();
        var moves = AutoComplete.Moves(_state!);
        var (starts, _) = AutoSchedule(moves);
        for (int i = 0; i < moves.Count; i++)
            _autoQueue.Enqueue((moves[i], now + AutoStartDelay + starts[i]));
        _hintAt = double.NegativeInfinity;
        _autoFlashAt = now;
        Redraw();
        return true;
    }

    /// <summary>
    /// Makes every auto-complete move whose time has come, each at its scheduled time (not
    /// whenever a frame happens to be drawn), so the pictures are the same however often it runs.
    /// </summary>
    private void AdvanceAuto(double now)
    {
        if (_autoQueue.Count == 0) return;
        var layout = new TableLayout(RenderSize);
        while (_autoQueue.TryPeek(out var next) && next.At <= now)
        {
            _autoQueue.Dequeue();
            var move = next.Move;
            if (move == Move.Draw)
            {
                var card = _state!.Stock[^1];
                Play(move);
                _flights.Add(new CardFlight(card, PileKind.Waste, next.At));
            }
            else if (move.To.Kind == PileKind.Stock)
            {
                var top = _state!.Waste[^1];
                Play(move);
                _flights.RemoveAll(f => f.To == PileKind.Waste);
                _flights.Add(new CardFlight(top, PileKind.Stock, next.At, WholePile: true));
            }
            else
            {
                var from = layout.TopCardRect(_state!, move.From);
                var card = move.From.Kind == PileKind.Waste ? _state!.Waste[^1] : _state!.Tableau[move.From.Index][^1].Card;
                Play(move, landsAt: next.At + AutoFlySeconds);
                if (move.From.Kind == PileKind.Waste)
                    _flights.RemoveAll(f => f.To == PileKind.Waste);
                _autoFlyers.Add(new AutoFlyer(card, from, move.To.Index, next.At));
            }
        }
    }

    /// <summary>True if there is a move to take back.</summary>
    public bool CanUndo => _history?.CanUndo ?? false;

    /// <summary>True until the game is won (and not while auto-complete runs): there may be a hint to give.</summary>
    public bool CanHint => _state is not null && !Rules.IsWon(_state) && !IsAutoCompleting;

    /// <summary>The move the hint is showing right now, if any.</summary>
    public Move? CurrentHint => HintShowing ? _hint : null;

    /// <summary>True while "no moves left" is showing.</summary>
    public bool ShowingNoMoves => HintShowing && _hint is null;

    private bool HintShowing => Clock.Now < _hintAt + HintSeconds;

    /// <summary>Play a legal move, remembering it so it can be undone. Ends any hint.</summary>
    /// <remarks><paramref name="landsAt"/> is when the moved card comes to rest: if it wins the game, the cascade follows that.</remarks>
    private GameState Play(Move move, double? landsAt = null)
    {
        _hintAt = double.NegativeInfinity;
        bool couldFinish = AutoComplete.CanFinish(_state!);
        _state = _history!.Play(move);
        _startedAt ??= Clock.Now;
        if (!couldFinish && AutoComplete.CanFinish(_state))
            _autoOfferedAt = Clock.Now;   // the last card has turned over: AUTO lights up
        if (Rules.IsWon(_state))
        {
            // The clock stops as the winning card comes to rest (for auto-complete, at its
            // scheduled time, so the recorded time doesn't depend on when a frame was drawn).
            _stoppedAt = landsAt ?? Clock.Now;
            _cascade = new CascadePlayer(_state, new TableLayout(RenderSize), (landsAt ?? Clock.Now) + CascadePause);
            var before = Stats.Load();
            var after = before.WithWin(ElapsedSeconds, MovesMade);
            Stats.Save(after);
            _winRecord = (before, after);
        }
        return _state;
    }

    /// <summary>
    /// Light up a move worth making (see <see cref="Hint"/>): the card or run to move and
    /// where it should go glow gold for a couple of seconds. If nothing helps, "no moves
    /// left" shows instead. Returns true if there was a move to show.
    /// </summary>
    public bool ShowHint()
    {
        if (!CanHint || _drag.IsHeld) return false;
        _hintFlashAt = Clock.Now;
        var asked = _state!;
        int ticket = ++_hintTicket;

        if (FindHintsInBackground)
        {
            Redraw();   // light the button now; the glow follows when the search is done
            Task.Run(() => Hint.Find(asked)).ContinueWith(found =>
            {
                // Only if nothing has changed since it was asked for.
                if (ticket == _hintTicket && _state == asked)
                    BeginHint(found.Result);
            }, TaskScheduler.FromCurrentSynchronizationContext());
            return true;
        }

        BeginHint(Hint.Find(asked));
        return _hint is not null;
    }

    private void BeginHint(Move? hint)
    {
        _hint = hint;
        _hintAt = Clock.Now;
        Redraw();
    }

    private int _hintTicket;

    /// <summary>
    /// When set (in the window), the hint search runs off the UI thread, so a deal it can't
    /// solve quickly never freezes the table. Offscreen it runs straight away, so a recording
    /// shows the glow on the exact frame the button was pressed.
    /// </summary>
    public bool FindHintsInBackground { get; set; }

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
            AdvanceAuto(now);
            _autoFlyers.RemoveAll(f => now >= f.StartsAt + AutoFlySeconds);
            return _drag.IsBusy(now) || _flips.Count > 0 || _flights.Count > 0 || _autoQueue.Count > 0 || _autoFlyers.Count > 0
                || (_cascade is not null && now < _cascade.EndsAt)
                || now < Math.Max(Math.Max(_undoFlashAt, _hintFlashAt), Math.Max(Math.Max(_autoFlashAt, _newFlashAt), _statsFlashAt)) + ButtonFlashSeconds
                || now < _hintAt + HintSeconds
                || (now < _autoOfferedAt + HintSeconds && _autoQueue.Count == 0 && _state is not null && AutoComplete.CanFinish(_state));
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
    /// A press on the UNDO button takes back the last move; on HINT, shows a hint. A press on
    /// the stock draws a card (or, once the stock is empty, turns the waste back over). A press
    /// on the waste card, a foundation card or a face-up tableau card picks it up. A second
    /// press on a top card soon after the first (a double-click) sends it up to a foundation
    /// if it fits one. Any press on the table ends a hint that is showing.
    /// </summary>
    public void PointerDown(Point p)
    {
        if (_state is null || _drag.IsHeld || IsAutoCompleting) return;
        double now = Clock.Now;
        var layout = new TableLayout(RenderSize);

        // The STATS panel is open: a click anywhere closes it, and does nothing else.
        if (_statsOpen)
        {
            _statsOpen = false;
            _lastPress = null;
            Redraw();
            return;
        }

        // Won: once the cascade has begun, a click anywhere deals the next game (cutting the
        // cascade short if it is still running). Before that, only UNDO and NEW still work.
        if (_cascade is not null)
        {
            if (CascadeStarted || layout.NewButtonRect.Contains(p)) NewGame();
            else if (layout.UndoButtonRect.Contains(p)) Undo();
            _lastPress = null;
            return;
        }

        if (layout.NewButtonRect.Contains(p))
        {
            _lastPress = null;
            NewGame();
            return;
        }
        if (layout.StatsButtonRect.Contains(p))
        {
            _lastPress = null;
            ShowStats();
            return;
        }
        if (layout.AutoButtonRect.Contains(p))
        {
            _lastPress = null;
            StartAutoComplete();
            return;
        }
        if (layout.UndoButtonRect.Contains(p))
        {
            _lastPress = null;
            Undo();
            return;
        }
        if (layout.HintButtonRect.Contains(p))
        {
            _lastPress = null;
            ShowHint();
            return;
        }
        if (HintShowing)
        {
            _hintAt = double.NegativeInfinity;
            InvalidateVisual();
        }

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
        Play(move, landsAt: now + DragController.SendSeconds);
        if (uncovers)
            _flips.Add(new CardFlip(from.Index, _state!.Tableau[from.Index][^1].Card, now + DragController.SendSeconds * 0.5));
        if (from.Kind == PileKind.Waste)
            _flights.RemoveAll(fl => fl.To == PileKind.Waste);
        _drag.Send([card], [start], lift, Pile.Foundation(f), now);
        Redraw();
        return true;
    }

    /// <summary>
    /// Take back the last move, playing it backwards: the cards fly back where they came from
    /// (turning a card they had uncovered face down again under them), a drawn card turns back
    /// onto the stock, and a turned-over stock is laid out on the waste again. Works while
    /// cards are still moving, but not while one is in the hand. Returns true if a move was undone.
    /// </summary>
    public bool Undo()
    {
        if (_history is not { CanUndo: true } || _drag.IsHeld || IsAutoCompleting || CascadeStarted) return false;
        double now = Clock.Now;
        var layout = new TableLayout(RenderSize);
        var after = _state!;
        var move = _history.Undo()!.Value.Move;
        var before = _history.Current;
        _flips.Clear();
        _flights.Clear();
        _autoFlyers.Clear();
        _cascade = null;   // taking back the winning move: no cascade after all
        _hintAt = double.NegativeInfinity;
        if (_stoppedAt is { } stopped)
        {
            // Not won after all: the clock carries on from where it stopped.
            _startedAt += now - stopped;
            _stoppedAt = null;
        }
        if (_winRecord is { } record)
        {
            Stats.Save(record.Before);   // ... and the win comes off the record
            _winRecord = null;
        }

        if (move.From.Kind == PileKind.Stock)
        {
            _drag.Stop();
            _state = before;
            _flights.Add(new CardFlight(after.Waste[^1], PileKind.Stock, now));
        }
        else if (move.To.Kind == PileKind.Stock)
        {
            _drag.Stop();
            _state = before;
            _flights.Add(new CardFlight(before.Waste[^1], PileKind.Waste, now, WholePile: true));
        }
        else
        {
            // The cards start from where they lie now, or from wherever they are on their way there.
            var start = Homes(layout, move.To, move.Count);
            double lift = 0;
            if (_drag.IsActive && _drag.Home == move.To && _drag.Cards.Count == move.Count
                && _drag.Animate(now, start) is { } moving)
                (start, lift) = (moving.Rects, moving.Lift);

            Card[] cards = move.To.Kind switch
            {
                PileKind.Tableau => after.Tableau[move.To.Index].TakeLast(move.Count).Select(t => t.Card).ToArray(),
                PileKind.Foundation => [after.Foundations[move.To.Index][^1]],
                _ => [after.Waste[^1]],
            };

            _state = before;
            if (Rules.Uncovers(before, move))
            {
                var column = before.Tableau[move.From.Index];
                _flips.Add(new CardFlip(move.From.Index, column[^(move.Count + 1)].Card, now, FaceUp: false, Depth: move.Count));
            }
            _drag.Send(cards, start, lift, move.From, now);
        }

        _undoFlashAt = now;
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
            Play(Move.Draw);
            _flights.Add(new CardFlight(card, PileKind.Waste, now));
        }
        else if (Rules.IsLegal(_state!, Move.Recycle(_state!.Waste.Count)))
        {
            var top = _state.Waste[^1];
            Play(Move.Recycle(_state.Waste.Count));
            _flights.RemoveAll(f => f.To == PileKind.Waste);
            _flights.Add(new CardFlight(top, PileKind.Stock, now, WholePile: true));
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
                Play(move, landsAt: now + DragController.SettleSeconds);
                settle = target;
                if (uncovers)
                    _flips.Add(new CardFlip(source.Index, _state!.Tableau[source.Index][^1].Card, now + FlipDelay));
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
    /// how many off the top of each column, foundation, the waste and the stock.
    /// </summary>
    private sealed class Hidden
    {
        /// <summary>More than any pile holds: the whole pile is hidden.</summary>
        public const int WholePile = 63;

        public readonly int[] Columns = new int[GameState.TableauColumns];
        public readonly int[] Foundations = new int[GameState.FoundationCount];
        public int Waste, Stock;

        public void Add(Pile pile, int count)
        {
            switch (pile.Kind)
            {
                case PileKind.Tableau: Columns[pile.Index] = Math.Max(Columns[pile.Index], count); break;
                case PileKind.Foundation: Foundations[pile.Index] += count; break;
                case PileKind.Waste: Waste = Math.Min(Waste + count, WholePile); break;
                case PileKind.Stock: Stock = Math.Min(Stock + count, WholePile); break;
            }
        }

        /// <summary>All of it in one number, for the cached layer's key.</summary>
        public long Packed()
        {
            long packed = 0;
            for (int col = 0; col < Columns.Length; col++)
                packed |= (long)Math.Min(Columns[col], 31) << (col * 5);
            packed |= (long)Waste << 35;
            packed |= (long)Stock << 41;
            for (int f = 0; f < Foundations.Length; f++)
                packed |= (long)Math.Min(Foundations[f], 15) << (47 + f * 4);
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

        // A flip only plays while its card is still where it was in its column.
        _flips.RemoveAll(f => _state.Tableau[f.Column] is var c && (c.Count <= f.Depth || c[^(f.Depth + 1)].Card != f.Card));
        foreach (var flip in _flips)
            hidden.Add(Pile.Tableau(flip.Column), flip.Depth + 1);

        foreach (var flight in _flights)
            hidden.Add(new Pile(flight.To), flight.WholePile ? Hidden.WholePile : 1);

        foreach (var flyer in _autoFlyers)
            hidden.Add(Pile.Foundation(flyer.Foundation), 1);

        bool cascading = _cascade is not null && now >= _cascade.StartsAt;
        if (cascading)
            for (int f = 0; f < GameState.FoundationCount; f++)
                hidden.Add(Pile.Foundation(f), _cascade!.LaunchedFrom(f, now));

        if (StaticLayerScale is { } scale)
            dc.DrawImage(StaticLayer(layout, hidden, scale), new Rect(RenderSize));
        else
            DrawStatic(dc, layout, hidden);

        // The cascade's trails lie over the table, under the buttons, which stay readable.
        if (cascading)
            _cascade!.Draw(dc, now, StaticLayerScale ?? VisualTreeHelper.GetDpi(this).DpiScaleX);

        DrawButton(dc, layout.UndoButtonRect, "UNDO", CanUndo && _autoQueue.Count == 0 && !cascading, flash: 1 - (now - _undoFlashAt) / ButtonFlashSeconds);
        DrawButton(dc, layout.HintButtonRect, "HINT", CanHint, flash: 1 - (now - _hintFlashAt) / ButtonFlashSeconds);
        bool canAuto = CanAutoComplete;
        DrawButton(dc, layout.AutoButtonRect, "AUTO", canAuto, flash: 1 - (now - _autoFlashAt) / ButtonFlashSeconds);
        double offered = now - _autoOfferedAt;
        if (canAuto && offered < HintSeconds)   // it has just become possible: make the button glow
            DrawGlow(dc, layout.AutoButtonRect, layout.CardWidth,
                Math.Min(Easing.Clamp01(offered / 0.15), Easing.Clamp01((HintSeconds - offered) / 0.35)), offered / GlowPulseSeconds % 1);
        DrawButton(dc, layout.NewButtonRect, "NEW", _autoQueue.Count == 0, flash: 1 - (now - _newFlashAt) / ButtonFlashSeconds);
        DrawButton(dc, layout.StatsButtonRect, "STATS", _autoQueue.Count == 0 && _cascade is null, flash: 1 - (now - _statsFlashAt) / ButtonFlashSeconds);
        DrawStatus(dc, layout.StatusRect);

        foreach (var flip in _flips)
        {
            var rect = layout.TableauCardRects(flip.Column, _state.Tableau[flip.Column])[^(flip.Depth + 1)];
            double t = (now - flip.StartsAt) / FlipSeconds;
            if (t <= 0)
            {
                if (flip.FaceUp) CardPainter.DrawBack(dc, rect);
                else CardPainter.DrawFace(dc, flip.Card, rect);
            }
            else DrawTurning(dc, flip.Card, rect, Easing.InOutSine(t), endsFaceUp: flip.FaceUp);
        }

        foreach (var flight in _flights)
        {
            double e = Easing.InOutSine((now - flight.StartsAt) / DealSeconds);
            var (from, to) = flight.To == PileKind.Waste ? (layout.StockRect, layout.WasteRect) : (layout.WasteRect, layout.StockRect);
            var rect = new Rect(from.X + (to.X - from.X) * e, from.Y + (to.Y - from.Y) * e, from.Width, from.Height);
            DrawTurning(dc, flight.Card, rect, e, endsFaceUp: flight.To == PileKind.Waste);
        }

        if (HintShowing)
        {
            // Fade in quickly, pulse, fade out at the end.
            double age = now - _hintAt;
            double fade = Math.Min(Easing.Clamp01(age / 0.15), Easing.Clamp01((HintSeconds - age) / 0.35));
            if (_hint is { } hint)
            {
                double phase = age / GlowPulseSeconds % 1;   // 0 at the start of each pulse
                foreach (var rect in HintRects(layout, hint))
                    DrawGlow(dc, rect, layout.CardWidth, fade, phase);
            }
            else
            {
                dc.PushOpacity(fade);
                DrawButton(dc, layout.MessageRect, "NO MOVES LEFT", enabled: true, flash: 0);
                dc.Pop();
            }
        }

        // Auto-complete: each card rises off the table and lands on its foundation; later ones fly over earlier ones.
        foreach (var flyer in _autoFlyers)
        {
            double e = Easing.InOutSine((now - flyer.StartsAt) / AutoFlySeconds);
            var to = layout.FoundationRect(flyer.Foundation);
            var from = flyer.From;
            var rect = new Rect(from.X + (to.X - from.X) * e, from.Y + (to.Y - from.Y) * e, to.Width, to.Height);
            DrawLifted(dc, flyer.Card, rect, 0.8 * Math.Sin(Math.PI * e));
        }

        if (moving is { } m)
            for (int i = 0; i < m.Rects.Length; i++)
                DrawLifted(dc, _drag.Cards[i], m.Rects[i], m.Lift);

        if (_cascade is not null && now >= _cascade.EndsAt && _winRecord is { } record)
            DrawStatsPanel(dc, layout, record.After, record.Before, won: true);
        else if (_statsOpen)
        {
            dc.DrawRectangle(Deco.Solid(Color.FromArgb(0x70, 0, 0, 0)), null, new Rect(RenderSize));   // dim the table behind
            DrawStatsPanel(dc, layout, _panelStats, before: null, won: false);
        }
    }

    /// <summary>
    /// What a hint lights up: the card or run to move (or the stock, to draw or turn the waste
    /// back over), and the top of the pile it should go on.
    /// </summary>
    private IEnumerable<Rect> HintRects(TableLayout layout, Move hint)
    {
        if (hint.From.Kind == PileKind.Stock || hint.To.Kind == PileKind.Stock)
        {
            yield return layout.StockRect;
            yield break;
        }

        if (hint.From.Kind == PileKind.Tableau)
        {
            var rects = layout.TableauCardRects(hint.From.Index, _state!.Tableau[hint.From.Index]);
            var run = rects[^hint.Count];
            run.Union(rects[^1]);
            yield return run;
        }
        else
            yield return layout.TopCardRect(_state!, hint.From);

        yield return layout.TopCardRect(_state!, hint.To);
    }

    private static readonly Color GlowColor = Color.FromRgb(0xFF, 0xDF, 0x6E);

    /// <summary>How often the hint glow pulses, and sends a ripple out.</summary>
    public const double GlowPulseSeconds = 0.8;

    /// <summary>How far outside a card the glow's solid line runs, in 1/160ths of a card width.</summary>
    public const double GlowOffset = 7;

    /// <summary>
    /// A gold glow around a card or run, made to be seen even in a small video: a light gold
    /// wash over the cards, a thick solid line just outside them inside wide soft halos, and
    /// a ripple that spreads out and fades once every pulse. <paramref name="fade"/> 0..1 fades
    /// it all in and out; <paramref name="phase"/> 0..1 is how far through the current pulse it is.
    /// </summary>
    private static void DrawGlow(DrawingContext dc, Rect rect, double cardWidth, double fade, double phase)
    {
        double u = cardWidth / 160, radius = 12 * u;
        fade = Easing.Clamp01(fade);
        double beat = 0.85 + 0.15 * Math.Cos(2 * Math.PI * phase);   // never dips below 70%
        Brush Gold(double alpha) => Deco.Solid(Color.FromArgb((byte)(255 * Easing.Clamp01(alpha * fade)), GlowColor.R, GlowColor.G, GlowColor.B));

        dc.DrawRoundedRectangle(Gold(0.16 * beat), null, rect, radius * 0.6, radius * 0.6);

        var line = rect;
        line.Inflate(GlowOffset * u, GlowOffset * u);
        foreach (var (thickness, alpha) in new[] { (30 * u, 0.16), (17 * u, 0.3), (9 * u, 0.55), (5 * u, 1.0) })
            dc.DrawRoundedRectangle(null, new Pen(Gold(alpha * beat), thickness), line, radius, radius);

        var ripple = line;
        double spread = 26 * u * Easing.OutCubic(phase);
        ripple.Inflate(spread, spread);
        dc.DrawRoundedRectangle(null, new Pen(Gold(0.8 * (1 - phase)), 4 * u), ripple, radius + spread, radius + spread);
    }

    private static readonly Brush PanelFill = Deco.Solid(Color.FromArgb(0xF0, Deco.NavyColor.R, Deco.NavyColor.G, Deco.NavyColor.B));
    private static readonly Brush PanelBand = Deco.Solid(Color.FromArgb(0x90, 0x24, 0x36, 0x5E));
    private static readonly Brush PlateFill = Deco.Solid(Color.FromArgb(0xC8, Deco.NavyColor.R, Deco.NavyColor.G, Deco.NavyColor.B));

    /// <summary>
    /// The statistics panel over the middle of the table: navy, framed twice in gold, a title,
    /// then one row per figure, its name in gold on the left and the figure in ivory on the
    /// right. After a win (<paramref name="won"/>) it is titled YOU WIN, says how this game
    /// went, and marks each record the game has just set (compared with <paramref name="before"/>)
    /// NEW BEST. Under it, on the felt, what a click will do.
    /// </summary>
    private void DrawStatsPanel(DrawingContext dc, TableLayout layout, Statistics stats, Statistics? before, bool won)
    {
        var p = layout.StatsPanelRect;
        double h = RenderSize.Height, edge = h * 0.004, cx = p.X + p.Width / 2;
        dc.DrawRoundedRectangle(PanelFill, new Pen(Deco.Gold, edge * 1.5), p, edge * 3, edge * 3);
        var inner = p;
        inner.Inflate(-edge * 4, -edge * 4);
        dc.DrawRoundedRectangle(null, new Pen(Deco.Gold, edge * 0.6), inner, edge * 2, edge * 2);

        // Draw text so its capitals are centred on the line at y.
        void Line(string text, Brush brush, Typeface face, double size, double tracking, double x, double y)
        {
            var caps = Deco.Text("HMX0", face, size, out _).Bounds;
            Deco.DrawTrackedText(dc, text, brush, size, tracking, x, y - (caps.Top + caps.Height / 2), face);
        }
        double Width(string text, double size, double tracking) => Deco.TrackedWidth(text, size, tracking, Deco.ButtonFace);

        // Title, and (after a win) how this game went.
        double titleSize = won ? h * 0.075 : h * 0.052;
        Line(won ? "YOU WIN" : "STATISTICS", Deco.Gold, Deco.LegendFace, titleSize, titleSize * 0.18, cx, p.Y + p.Height * (won ? 0.11 : 0.14));
        if (won)
        {
            double sub = h * 0.024;
            Line($"THIS GAME   {FormatTime(ElapsedSeconds)}   ·   {MovesMade} MOVES", StatusValue, Deco.ButtonFace, sub, sub * 0.15, cx, p.Y + p.Height * 0.215);
        }
        double ruleY = p.Y + p.Height * 0.27, half = p.Width * 0.38, d = h * 0.006;
        dc.DrawLine(new Pen(Deco.Gold, edge * 0.5), new Point(cx - half, ruleY), new Point(cx + half, ruleY));
        dc.DrawGeometry(Deco.LabelGold, null, Deco.Polygon(cx, ruleY - d, cx + d, ruleY, cx, ruleY + d, cx - d, ruleY));

        string Or(object? value) => value?.ToString() ?? "—";
        var rows = new (string Label, string Value, bool NewBest)[]
        {
            ("GAMES PLAYED", stats.GamesPlayed.ToString(), false),
            ("GAMES WON", stats.GamesWon.ToString(), false),
            ("WIN RATE", $"{Math.Round(stats.WinRate * 100, MidpointRounding.AwayFromZero):0}%", false),
            ("CURRENT STREAK", stats.CurrentStreak.ToString(), false),
            ("BEST STREAK", stats.BestStreak.ToString(), before is not null && stats.BestStreak > before.BestStreak),
            ("BEST TIME", stats.BestTimeSeconds is { } best ? FormatTime(best) : "—",
                before is not null && stats.BestTimeSeconds is { } now && !(before.BestTimeSeconds <= now)),
            ("FEWEST MOVES", Or(stats.FewestMoves), before is not null && stats.FewestMoves is { } fewest && !(before.FewestMoves <= fewest)),
        };

        double top = p.Y + p.Height * 0.31, rowHeight = p.Height * 0.635 / rows.Length;
        double left = p.X + p.Width * 0.08, right = p.Right - p.Width * 0.08;
        double labelSize = h * 0.021, valueSize = h * 0.03, tagSize = h * 0.017;
        for (int i = 0; i < rows.Length; i++)
        {
            var (label, value, newBest) = rows[i];
            double y = top + (i + 0.5) * rowHeight;
            if (i % 2 == 1)
                dc.DrawRoundedRectangle(PanelBand, null, new Rect(p.X + p.Width * 0.05, y - rowHeight / 2, p.Width * 0.9, rowHeight), edge, edge);

            double labelWidth = Width(label, labelSize, labelSize * 0.2);
            Line(label, Deco.LabelGold, Deco.ButtonFace, labelSize, labelSize * 0.2, left + labelWidth / 2, y);
            double valueWidth = Width(value, valueSize, valueSize * 0.05);
            Line(value, StatusValue, Deco.ButtonFace, valueSize, valueSize * 0.05, right - valueWidth / 2, y);

            if (newBest)   // a gold tag just left of the figure
            {
                const string Tag = "NEW BEST";
                double tagWidth = Width(Tag, tagSize, tagSize * 0.2);
                var pill = new Rect(right - valueWidth - h * 0.014 - tagWidth - tagSize * 1.6, y - tagSize * 0.95, tagWidth + tagSize * 1.6, tagSize * 1.9);
                dc.DrawRoundedRectangle(Deco.Gold, null, pill, pill.Height / 2, pill.Height / 2);
                Line(Tag, Deco.Solid(Deco.NavyColor), Deco.ButtonFace, tagSize, tagSize * 0.2, pill.X + pill.Width / 2, y);
            }
        }

        // Under the panel, on the felt: what a click does now.
        string next = won ? "CLICK FOR A NEW GAME" : "CLICK TO CLOSE";
        double small = h * 0.024;
        double plateWidth = Width(next, small, small * 0.22) + small * 3;
        var plate = new Rect(cx - plateWidth / 2, p.Bottom + h * 0.02, plateWidth, small * 2.1);
        dc.DrawRoundedRectangle(PlateFill, null, plate, plate.Height / 2, plate.Height / 2);
        Line(next, Deco.LabelGold, Deco.ButtonFace, small, small * 0.22, cx, plate.Y + plate.Height / 2);
    }

    private static readonly Brush ButtonFill = Deco.Solid(Color.FromArgb(0xF0, Deco.NavyColor.R, Deco.NavyColor.G, Deco.NavyColor.B));
    private static readonly Color ButtonGlow = Color.FromRgb(0xE9, 0xD3, 0x92);

    /// <summary>
    /// An art-deco button: navy, framed twice in gold, its label in widely spaced gold capitals
    /// between two small diamonds. Faded when it can't be used; glowing for a moment after a
    /// press (<paramref name="flash"/> 1 just pressed, 0 or less not lit).
    /// </summary>
    private static void DrawButton(DrawingContext dc, Rect r, string label, bool enabled, double flash)
    {
        double edge = r.Height * 0.05, radius = r.Height * 0.16;
        dc.PushOpacity(enabled ? 1 : 0.4);
        dc.DrawRoundedRectangle(ButtonFill, new Pen(Deco.Gold, edge * 1.2), r, radius, radius);
        if (flash > 0)
            dc.DrawRoundedRectangle(Deco.Solid(Color.FromArgb((byte)(110 * Math.Min(flash, 1)), ButtonGlow.R, ButtonGlow.G, ButtonGlow.B)),
                null, r, radius, radius);

        var inner = r;
        inner.Inflate(-edge * 2.4, -edge * 2.4);
        dc.DrawRoundedRectangle(null, new Pen(Deco.Gold, edge * 0.5), inner, radius * 0.6, radius * 0.6);

        double size = r.Height * 0.42, cy = r.Y + r.Height / 2;
        var bounds = Deco.Text(label, Deco.ButtonFace, size, out _).Bounds;
        Deco.DrawTrackedText(dc, label, Deco.LabelGold, size, tracking: size * 0.2, centreX: r.X + r.Width / 2,
            top: cy - (bounds.Top + bounds.Height / 2), face: Deco.ButtonFace);

        double d = r.Height * 0.08, inset = r.Height * 0.4;
        foreach (double x in new[] { r.Left + inset, r.Right - inset })
            dc.DrawGeometry(Deco.LabelGold, null, Deco.Polygon(x, cy - d, x + d, cy, x, cy + d, x - d, cy));
        dc.Pop();
    }

    private static readonly Brush StatusValue = Deco.Solid(Color.FromRgb(0xF6, 0xEE, 0xD8));

    /// <summary>"0:42", or "1:02:42" after an hour.</summary>
    public static string FormatTime(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Floor(Math.Max(seconds, 0)));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }

    /// <summary>
    /// The status panel: navy, framed in gold like the buttons, with three rows, each a small
    /// gold label over its value: the game number, the moves made, and the time played.
    /// </summary>
    private void DrawStatus(DrawingContext dc, Rect r)
    {
        double edge = r.Width * 0.02, radius = r.Width * 0.065;
        dc.DrawRoundedRectangle(ButtonFill, new Pen(Deco.Gold, edge * 1.2), r, radius, radius);
        var inner = r;
        inner.Inflate(-edge * 2.4, -edge * 2.4);
        dc.DrawRoundedRectangle(null, new Pen(Deco.Gold, edge * 0.5), inner, radius * 0.6, radius * 0.6);

        var rows = new (string Label, string Value)[]
        {
            ("GAME", $"#{_state!.Seed}"),
            ("MOVES", MovesMade.ToString()),
            ("TIME", FormatTime(ElapsedSeconds)),
        };
        double rowHeight = inner.Height / rows.Length, cx = r.X + r.Width / 2;
        double labelSize = rowHeight * 0.23, valueSize = rowHeight * 0.48;
        // Line every value up on the digits, whatever they are, so the numbers don't jump about.
        var digits = Deco.Text("0123456789#:", Deco.ButtonFace, valueSize, out _).Bounds;
        var capitals = Deco.Text("GAMESTIOV", Deco.ButtonFace, labelSize, out _).Bounds;
        for (int i = 0; i < rows.Length; i++)
        {
            double top = inner.Y + i * rowHeight;
            Deco.DrawTrackedText(dc, rows[i].Label, Deco.LabelGold, labelSize, tracking: labelSize * 0.3, centreX: cx,
                top: top + rowHeight * 0.25 - (capitals.Top + capitals.Height / 2), face: Deco.ButtonFace);
            Deco.DrawTrackedText(dc, rows[i].Value, StatusValue, valueSize, tracking: valueSize * 0.06, centreX: cx,
                top: top + rowHeight * 0.62 - (digits.Top + digits.Height / 2), face: Deco.ButtonFace);
            if (i > 0)   // a thin gold rule between rows, with a diamond in the middle
            {
                double y = top, half = inner.Width * 0.3, d = labelSize * 0.25;
                dc.DrawLine(new Pen(Deco.Gold, edge * 0.4), new Point(cx - half, y), new Point(cx + half, y));
                dc.DrawGeometry(Deco.LabelGold, null, Deco.Polygon(cx, y - d, cx + d, y, cx, y + d, cx - d, y));
            }
        }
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

    private void DrawStock(DrawingContext dc, TableLayout layout, int hidden)
    {
        var slot = layout.StockRect;
        int showing = _state!.Stock.Count - hidden;
        if (showing <= 0)
        {
            CardPainter.DrawSlot(dc, slot, SlotKind.Stock);
            return;
        }

        // Cards underneath peek out down and to the right, so the pile reads as a stack.
        double step = layout.CardWidth * 0.018;
        for (int layer = StockDepthLayers(showing); layer >= 1; layer--)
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
