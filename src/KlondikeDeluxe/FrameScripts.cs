using System.Collections.Immutable;
using System.Windows;
using Klondike.Core;

namespace KlondikeDeluxe;

public enum PointerAction { Down, Move, Up }

/// <summary>One scripted pointer event at a time in seconds from the start of the recording.</summary>
public readonly record struct PointerEvent(double Time, PointerAction Action, Point Position);

/// <summary>
/// A scripted performance: pointer events, how long to keep recording, and the position
/// the game should be in at the end (so --check can verify the script did what it says).
/// <see cref="Start"/>, when set, is a position partway through the deal's game to start
/// from, reached off camera, instead of the deal itself; <see cref="Played"/> is how far
/// into the game that is (moves made and seconds on the clock). <see cref="Stats"/> are the
/// statistics the recording starts with (kept in memory, never the player's own), and
/// <see cref="ExpectedStats"/>, when set, what they should be at the end.
/// </summary>
public sealed record FrameScript(string Name, double Duration, IReadOnlyList<PointerEvent> Events, GameState Expected, GameState? Start = null,
    (int Moves, double Seconds)? Played = null, Statistics? Stats = null, Statistics? ExpectedStats = null)
{
    /// <summary>Set a table up to perform this script: its statistics, and where in the game it starts.</summary>
    public void Prepare(TableView view)
    {
        view.Stats = new MemoryStatsStore(Stats);
        if (Start is not { } start) return;
        if (Played is { } played) view.StartFrom(start, played.Moves, played.Seconds);
        else view.State = start;
    }

    public int FrameCount => (int)Math.Ceiling(Duration * FrameScripts.FramesPerSecond) + 1;
}

/// <summary>
/// The named scripts that --frames --script can play. Each is built for the actual
/// deal and table size, so it aims at real cards.
/// </summary>
public static class FrameScripts
{
    public const int FramesPerSecond = 60;

    /// <param name="Suits">Can the script be performed in this deal? Null: in any deal.</param>
    /// <param name="Prefers">Is this deal a good one to pick when no --seed is given? Null: any it suits.</param>
    private sealed record Entry(Func<GameState, TableLayout, FrameScript> Build, Func<GameState, bool>? Suits = null, Func<GameState, bool>? Prefers = null);

    private static readonly Dictionary<string, Entry> Scripts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["drag"] = new(Drag),
        ["rules"] = new(RulesDemo, Suits: state => UncoveringMove(state) is not null),
        ["run"] = new(RunDemo, Suits: state => RunSetup(state) is not null),
        ["stock"] = new(StockDemo, Suits: state => StockSetup(state) is not null),
        ["foundations"] = new(FoundationsDemo, Suits: state => FoundationPlan(state) is not null),
        // Any deal it can win will do; without --seed, it picks one with a short game.
        ["game"] = new(GameDemo, Suits: state => WinningLine.Find(state) is not null,
                       Prefers: state => WinningLine.Find(state) is { Count: <= MaxGameMoves }),
        ["undo"] = new(UndoDemo, Suits: state => UndoSetup(state) is not null),
        ["hint"] = new(HintDemo, Suits: state => HintPlan(state) is not null, Prefers: state => HintPlan(state, varied: true) is not null),
        // Any deal it can win will do; without --seed, it picks one that leaves plenty to finish, stock included.
        ["finish"] = new(FinishDemo, Suits: state => FinishStart(state) is not null,
                         Prefers: state => FinishStart(state) is { } start && CardsLeft(start) >= 30 && start.Stock.Count + start.Waste.Count >= 6),
        ["cascade"] = new(CascadeDemo),
        ["newgame"] = new(NewGameDemo, Suits: state => HintPlan(state) is not null, Prefers: state => HintPlan(state, varied: true) is not null),
        ["stats"] = new(StatsDemo),
    };

    public static IEnumerable<string> Names => Scripts.Keys;

    public static bool Exists(string name) => Scripts.ContainsKey(name);

    public static FrameScript Build(string name, GameState state, TableLayout layout) => Scripts[name].Build(state, layout);

    /// <summary>
    /// The deal a script plays when no --seed is given: the first game it can perform in
    /// (and prefers, if it has a preference), or null if any deal will do.
    /// </summary>
    public static int? PreferredSeed(string name) =>
        (Scripts[name].Prefers ?? Scripts[name].Suits) is { } prefers
            ? Enumerable.Range(1, 10_000).First(seed => prefers(GameState.Deal(seed)))
            : null;

    /// <summary>Can this script be performed in this deal?</summary>
    public static bool Suits(string name, GameState state) => Scripts[name].Suits?.Invoke(state) ?? true;

    // ---- Scripts ----

    /// <summary>
    /// Pick up the top card of the middle column, carry it in a loop around the table,
    /// let go over empty felt and watch it slide home.
    /// </summary>
    private static FrameScript Drag(GameState state, TableLayout layout)
    {
        const int column = 3;
        var top = TopRect(layout, state, column);
        var grab = new Point(top.X + top.Width * 0.5, top.Y + top.Height * 0.4);
        var size = layout.TableSize;
        Point At(double fx, double fy) => new(size.Width * fx, size.Height * fy);

        // Up towards the foundations, across the top to the stock side,
        // down through the empty felt and out to the right.
        Point[] path = [grab, At(0.64, 0.38), At(0.66, 0.2), At(0.42, 0.16), At(0.2, 0.36), At(0.24, 0.76), At(0.52, 0.86), At(0.8, 0.7)];

        var events = new List<PointerEvent>();
        double released = AddDrag(events, start: 0.5, path, seconds: 3.2);
        return new FrameScript("drag", released + DragController.SettleSeconds + 0.8, events, Expected: state);
    }

    /// <summary>
    /// A legal drop that uncovers a face-down card (which turns over), then an illegal
    /// drop that slides back.
    /// </summary>
    private static FrameScript RulesDemo(GameState state, TableLayout layout)
    {
        var legal = UncoveringMove(state)
            ?? throw new InvalidOperationException("This deal has no move that turns a card over; try another --seed, or leave --seed out.");
        var after = Rules.Apply(state, legal);
        var events = new List<PointerEvent>();

        // 1. Legal: carry the card over to its new column; it settles and uncovers a card.
        double released = AddMove(events, start: 0.6, state, legal, layout);
        double afterFlip = released + TableView.FlipDelay + TableView.FlipSeconds;

        // 2. Illegal: in the new position, carry a card onto a column where it may not go.
        var (bad, onto) = IllegalDrop(after);
        var badRect = TopRect(layout, after, bad);
        var badGrab = new Point(badRect.X + badRect.Width * 0.5, badRect.Y + badRect.Height * 0.3);
        var badDrop = badGrab + (TopRect(layout, after, onto).TopLeft - badRect.TopLeft) + new Vector(0, layout.CardHeight * 0.25);
        double released2 = AddDrag(events, start: afterFlip + 0.9, Arc(badGrab, badDrop, layout), seconds: 1.3);

        return new FrameScript("rules", released2 + DragController.SettleSeconds + 1.0, events, Expected: after);
    }

    /// <summary>
    /// Build a run by moving one card onto another column, then pick the run up by its
    /// bottom card and move it, whole, onto a third column.
    /// </summary>
    private static FrameScript RunDemo(GameState state, TableLayout layout)
    {
        var (build, runMove) = RunSetup(state)
            ?? throw new InvalidOperationException("This deal has no way to build and move a run; try another --seed, or leave --seed out.");
        var events = new List<PointerEvent>();

        double built = AddMove(events, start: 0.6, state, build, layout);
        var middle = Rules.Apply(state, build);
        double pause = Rules.Uncovers(state, build) ? TableView.FlipDelay + TableView.FlipSeconds : DragController.SettleSeconds;

        double moved = AddMove(events, start: built + pause + 0.8, middle, runMove, layout, seconds: 1.6);
        var after = Rules.Apply(middle, runMove);
        double end = moved + (Rules.Uncovers(middle, runMove) ? TableView.FlipDelay + TableView.FlipSeconds : DragController.SettleSeconds) + 1.0;
        return new FrameScript("run", end, events, Expected: after);
    }

    /// <summary>
    /// Click through a few cards from the stock, then drag the waste card onto a column it fits.
    /// </summary>
    private static FrameScript StockDemo(GameState state, TableLayout layout)
    {
        var (draws, play) = StockSetup(state)
            ?? throw new InvalidOperationException("In this deal no card from the first few draws plays onto the tableau; try another --seed, or leave --seed out.");
        var events = new List<PointerEvent>();
        var stock = layout.StockRect;
        var click = new Point(stock.X + stock.Width * 0.5, stock.Y + stock.Height * 0.55);

        const double ClickEvery = 0.75;
        var current = state;
        double lastClick = 0;
        for (int i = 0; i < draws; i++)
        {
            lastClick = 0.6 + i * ClickEvery;
            AddClick(events, lastClick, click);
            current = Rules.Apply(current, Move.Draw);
        }

        double released = AddMove(events, start: lastClick + TableView.DealSeconds + 0.8, current, play, layout);
        var after = Rules.Apply(current, play);
        return new FrameScript("stock", released + DragController.SettleSeconds + 1.0, events, Expected: after);
    }

    /// <summary>The longest winning line the "game" script will play, so the whole game fits in about a minute and a half.</summary>
    private const int MaxGameMoves = 110;

    /// <summary>
    /// A whole game from the deal to the win, at a brisk pace: stock clicks for draws, a
    /// double-click for every card that goes up, and a drag for every other move.
    /// </summary>
    private static FrameScript GameDemo(GameState state, TableLayout layout)
    {
        var line = WinningLine.Find(state)
            ?? throw new InvalidOperationException("No winning line found quickly for this deal; try another --seed, or leave --seed out.");
        var events = new List<PointerEvent>();
        const double Beat = 0.08;   // a breath between one move finishing and the next starting

        var current = state;
        double t = 0.8;
        for (int i = 0; i < line.Count; i++)
        {
            var move = line[i];
            if (move == Move.Draw && i + 1 < line.Count && line[i + 1] == Move.Draw)
            {
                // Run of draws: click on as soon as the last card is clear of the stock; let the last one land.
                AddClick(events, t, StockClick(layout));
                t += 0.3;
            }
            else
                t = AddPlay(events, t, current, move, layout, Beat);
            current = Rules.Apply(current, move);
        }

        // Then the cascade, and a few seconds on the win banner.
        return new FrameScript("game", t + TableView.CascadePause + CascadePlayer.Duration(current, layout) + 2.5, events, Expected: current);
    }

    /// <summary>
    /// A game one card from won: the king of clubs alone in column 1, everything else up.
    /// Its number is <paramref name="seed"/>, which also shapes the cascade that follows the win.
    /// </summary>
    public static GameState OneKingFromWon(int seed)
    {
        static ImmutableList<Card> UpTo(Suit suit, Rank top) =>
            Enumerable.Range(1, (int)top).Select(r => new Card((Rank)r, suit)).ToImmutableList();

        var king = new Card(Rank.King, Suit.Clubs);
        return new GameState(seed, [], [],
            [UpTo(Suit.Spades, Rank.King), UpTo(Suit.Hearts, Rank.King), UpTo(Suit.Clubs, Rank.Queen), UpTo(Suit.Diamonds, Rank.King)],
            Enumerable.Range(0, GameState.TableauColumns)
                .Select(c => c == 0 ? ImmutableList.Create(new TableauCard(king, FaceUp: true)) : ImmutableList<TableauCard>.Empty)
                .ToImmutableArray());
    }

    /// <summary>
    /// The last king is double-clicked up, the cards cascade off the foundations, the win
    /// banner shows, and a click deals the next game (the next number up, when recording).
    /// </summary>
    private static FrameScript CascadeDemo(GameState state, TableLayout layout)
    {
        var start = OneKingFromWon(state.Seed);
        var king = layout.TableauCardRects(0, start.Tableau[0])[^1];
        var events = new List<PointerEvent>();

        double second = AddDoubleClick(events, 1.0, new Point(king.X + king.Width * 0.5, king.Y + king.Height * 0.55));
        var won = Rules.Apply(start, new Move(Pile.Tableau(0), Pile.Foundation(2)));
        double ends = second + DragController.SendSeconds + TableView.CascadePause + CascadePlayer.Duration(won, layout);

        double click = ends + 2.5;   // a moment on the banner
        var size = layout.TableSize;
        AddClick(events, click, new Point(size.Width * 0.5, size.Height * 0.8));
        return new FrameScript("cascade", click + 1.5, events, Expected: GameState.Deal(state.Seed + 1), Start: start);
    }

    /// <summary>The record the "stats" script starts from: a few games in, on a winning streak.</summary>
    public static readonly Statistics StatsDemoStart = new(GamesPlayed: 11, GamesWon: 6, CurrentStreak: 2, BestStreak: 3, BestTimeSeconds: 251, FewestMoves: 139);

    /// <summary>How far into its game the "stats" script starts: moves made, and seconds on the clock.</summary>
    public const int StatsDemoMoves = 147;
    public const double StatsDemoSeconds = 233;

    /// <summary>
    /// A game under way, one king from won, with a few games already on the record. STATS is
    /// pressed and the panel shows the record so far; a click closes it. Then the last king is
    /// double-clicked up, the cards cascade off, and the panel comes back as YOU WIN with the
    /// win counted in: one more game and win, the streak up to three, and a new best time.
    /// </summary>
    private static FrameScript StatsDemo(GameState state, TableLayout layout)
    {
        var start = OneKingFromWon(state.Seed);
        var events = new List<PointerEvent>();

        var stats = layout.StatsButtonRect;
        AddClick(events, 1.0, new Point(stats.X + stats.Width * 0.5, stats.Y + stats.Height * 0.5));
        var panel = layout.StatsPanelRect;
        AddClick(events, 4.5, new Point(panel.X + panel.Width * 0.5, panel.Y + panel.Height * 0.6));   // a moment to read it

        var king = layout.TableauCardRects(0, start.Tableau[0])[^1];
        double second = AddDoubleClick(events, 5.5, new Point(king.X + king.Width * 0.5, king.Y + king.Height * 0.55));
        var won = Rules.Apply(start, new Move(Pile.Tableau(0), Pile.Foundation(2)));
        double lands = second + DragController.SendSeconds;
        double ends = lands + TableView.CascadePause + CascadePlayer.Duration(won, layout);

        var expected = StatsDemoStart.WithWin(StatsDemoSeconds + lands, StatsDemoMoves + 1);
        return new FrameScript("stats", ends + 4.0, events, Expected: won, Start: start,
            Played: (StatsDemoMoves, StatsDemoSeconds), Stats: StatsDemoStart, ExpectedStats: expected);
    }

    /// <summary>
    /// Starts at the moment the last face-down card has turned over in a winning game (AUTO
    /// glows), presses AUTO, and watches every remaining card fly up, through to YOU WIN.
    /// </summary>
    private static FrameScript FinishDemo(GameState state, TableLayout layout)
    {
        var start = FinishStart(state)
            ?? throw new InvalidOperationException("No winning line found quickly for this deal; try another --seed, or leave --seed out.");
        var moves = AutoComplete.Moves(start);
        var (_, ends) = TableView.AutoSchedule(moves);
        var button = layout.AutoButtonRect;
        var events = new List<PointerEvent>();

        const double Press = 1.8;   // long enough to see the table and AUTO lighting up
        AddClick(events, Press, new Point(button.X + button.Width * 0.5, button.Y + button.Height * 0.5));
        var won = moves.Aggregate(start, Rules.Apply);
        double cascade = TableView.CascadePause + CascadePlayer.Duration(won, layout);
        return new FrameScript("finish", Press + TableView.AutoStartDelay + ends + cascade + 2.5, events, Expected: won, Start: start);
    }

    /// <summary>
    /// The first position along a winning line where every tableau card is face up, so
    /// auto-complete can take over. Null if no winning line is found quickly.
    /// </summary>
    private static GameState? FinishStart(GameState deal)
    {
        if (WinningLine.Find(deal) is not { } line) return null;
        var state = deal;
        foreach (var move in line)
        {
            if (AutoComplete.CanFinish(state)) return state;
            state = Rules.Apply(state, move);
        }
        return null;
    }

    private static int CardsLeft(GameState state) => Deck.Size - state.Foundations.Sum(f => f.Count);

    /// <summary>
    /// Three times over: press HINT, watch the glow, then make the move it shows.
    /// </summary>
    private static FrameScript HintDemo(GameState state, TableLayout layout)
    {
        var hints = HintPlan(state)
            ?? throw new InvalidOperationException("This deal doesn't have three hints in a row; try another --seed, or leave --seed out.");
        var events = new List<PointerEvent>();
        var button = layout.HintButtonRect;
        var press = new Point(button.X + button.Width * 0.5, button.Y + button.Height * 0.5);

        var current = state;
        double t = 0.6;
        foreach (var hint in hints)
        {
            AddClick(events, t, press);
            t = AddPlay(events, t + 1.8, current, hint, layout, beat: 0.9);
            current = Rules.Apply(current, hint);
        }
        return new FrameScript("hint", t + 0.4, events, Expected: current);
    }

    /// <summary>
    /// The status panel at work: three moves (the clock starts with the first, and MOVES
    /// counts up), UNDO (which counts as a move too), a pause while the clock runs on, then
    /// NEW: the next game is dealt and the panel starts again from GAME #next, 0 moves, 0:00.
    /// </summary>
    private static FrameScript NewGameDemo(GameState state, TableLayout layout)
    {
        var moves = HintPlan(state)
            ?? throw new InvalidOperationException("This deal doesn't have three hints in a row; try another --seed, or leave --seed out.");
        var events = new List<PointerEvent>();

        var current = state;
        double t = 1.0;   // a moment on the fresh deal: 0 moves, 0:00
        foreach (var move in moves)
        {
            t = AddPlay(events, t, current, move, layout, beat: 0.6);
            current = Rules.Apply(current, move);
        }

        var undo = layout.UndoButtonRect;
        AddClick(events, t, new Point(undo.X + undo.Width * 0.5, undo.Y + undo.Height * 0.5));
        t += 2.6;   // the move flies back, and the clock ticks on

        var button = layout.NewButtonRect;
        AddClick(events, t, new Point(button.X + button.Width * 0.5, button.Y + button.Height * 0.5));
        return new FrameScript("newgame", t + 2.0, events, Expected: GameState.Deal(state.Seed + 1));
    }

    /// <summary>
    /// The first three hints in this deal, each played in turn. Null if the hints run out first.
    /// When <paramref name="varied"/> is set, also null unless none of them is a draw and at
    /// least one moves cards between columns, so the film shows more than clicks on the stock.
    /// </summary>
    private static List<Move>? HintPlan(GameState state, bool varied = false)
    {
        var hints = new List<Move>();
        for (int i = 0; i < 3; i++)
        {
            if (Hint.Find(state) is not { } hint) return null;
            hints.Add(hint);
            state = Rules.Apply(state, hint);
        }
        if (varied && (hints.Any(m => m.From.Kind == PileKind.Stock || m.To.Kind == PileKind.Stock)
                       || !hints.Any(m => m.From.Kind == PileKind.Tableau && m.To.Kind == PileKind.Tableau)))
            return null;
        return hints;
    }

    private static Point StockClick(TableLayout layout) =>
        new(layout.StockRect.X + layout.StockRect.Width * 0.5, layout.StockRect.Y + layout.StockRect.Height * 0.55);

    /// <summary>
    /// Make one move the way a player would: a click on the stock to draw or turn the waste
    /// over, a double-click to send a card up, a drag for anything else. Returns the time once
    /// it has finished moving (and any card it uncovered has turned over), plus <paramref name="beat"/>.
    /// </summary>
    private static double AddPlay(List<PointerEvent> events, double t, GameState state, Move move, TableLayout layout, double beat)
    {
        bool uncovers = Rules.Uncovers(state, move);
        if (move.From.Kind == PileKind.Stock || move.To.Kind == PileKind.Stock)
        {
            AddClick(events, t, StockClick(layout));
            return t + TableView.DealSeconds + beat;
        }
        if (move.To.Kind == PileKind.Foundation)
        {
            var card = layout.TopCardRect(state, move.From);
            double second = AddDoubleClick(events, t, new Point(card.X + card.Width * 0.5, card.Y + card.Height * 0.55));
            double flip = uncovers ? DragController.SendSeconds * 0.5 + TableView.FlipSeconds : 0;
            return second + Math.Max(DragController.SendSeconds, flip) + beat;
        }
        var (grab, drop) = GrabAndDrop(state, move, layout);
        double seconds = 0.35 + 0.35 * (drop - grab).Length / layout.TableSize.Width;
        double released = AddDrag(events, t, Arc(grab, drop, layout), seconds);
        double settle = uncovers ? TableView.FlipDelay + TableView.FlipSeconds : 0;
        return released + Math.Max(DragController.SettleSeconds, settle) + beat;
    }

    /// <summary>
    /// Play aces and twos up to the foundations, drawing from the stock when nothing else
    /// will go. Every play is dragged by hand except one, which is double-clicked.
    /// </summary>
    private static FrameScript FoundationsDemo(GameState state, TableLayout layout)
    {
        var plan = FoundationPlan(state)
            ?? throw new InvalidOperationException("This deal doesn't bring up two aces and two twos quickly; try another --seed, or leave --seed out.");
        int doubleClicked = DoubleClickedPlay(plan);
        var events = new List<PointerEvent>();
        var stock = layout.StockRect;
        var stockClick = new Point(stock.X + stock.Width * 0.5, stock.Y + stock.Height * 0.55);

        var current = state;
        double t = 0.6;
        for (int i = 0; i < plan.Count; i++)
        {
            var move = plan[i];
            double flip = Rules.Uncovers(current, move) ? TableView.FlipDelay + TableView.FlipSeconds : 0;
            if (move == Move.Draw)
            {
                AddClick(events, t, stockClick);
                t += 0.75;
            }
            else if (i == doubleClicked)
            {
                var card = layout.TopCardRect(current, move.From);
                double second = AddDoubleClick(events, t, new Point(card.X + card.Width * 0.5, card.Y + card.Height * 0.55));
                t = second + Math.Max(DragController.SendSeconds, flip) + 0.6;
            }
            else
            {
                double released = AddMove(events, t, current, move, layout, seconds: 1.1);
                t = released + Math.Max(DragController.SettleSeconds, flip) + 0.5;
            }
            current = Rules.Apply(current, move);
        }
        return new FrameScript("foundations", t + 0.6, events, Expected: current);
    }

    /// <summary>
    /// Three moves: a draw from the stock, a drag that turns a card over, and a double-click
    /// that sends a card up to a foundation. Then UNDO is pressed three times, and each move
    /// plays backwards until the table is back at the deal.
    /// </summary>
    private static FrameScript UndoDemo(GameState state, TableLayout layout)
    {
        var (drag, up) = UndoSetup(state)
            ?? throw new InvalidOperationException("In this deal no drag turns a card over after a draw, with a card to send up next; try another --seed, or leave --seed out.");
        var events = new List<PointerEvent>();
        var stock = layout.StockRect;

        // 1. Draw.
        AddClick(events, 0.6, new Point(stock.X + stock.Width * 0.5, stock.Y + stock.Height * 0.55));
        var drawn = Rules.Apply(state, Move.Draw);

        // 2. A drag that turns a card over.
        double released = AddMove(events, 0.6 + TableView.DealSeconds + 0.7, drawn, drag, layout);
        var dragged = Rules.Apply(drawn, drag);

        // 3. A double-click that sends a card up.
        double t = released + TableView.FlipDelay + TableView.FlipSeconds + 0.7;
        var card = layout.TopCardRect(dragged, up.From);
        double second = AddDoubleClick(events, t, new Point(card.X + card.Width * 0.5, card.Y + card.Height * 0.55));
        double flip = Rules.Uncovers(dragged, up) ? DragController.SendSeconds * 0.5 + TableView.FlipSeconds : 0;
        t = second + Math.Max(DragController.SendSeconds, flip) + 1.2;

        // 4. UNDO, three times: each move plays backwards.
        var undo = layout.UndoButtonRect;
        var press = new Point(undo.X + undo.Width * 0.5, undo.Y + undo.Height * 0.5);
        for (int i = 0; i < 3; i++)
        {
            AddClick(events, t, press);
            t += 1.1;
        }
        return new FrameScript("undo", t + 0.6, events, Expected: state);
    }

    /// <summary>
    /// After drawing one card: a drag between columns that turns a card over, then a card
    /// (from a column or the waste) that can go up to a foundation.
    /// </summary>
    private static (Move Drag, Move Up)? UndoSetup(GameState state)
    {
        if (!Rules.IsLegal(state, Move.Draw)) return null;
        var drawn = Rules.Apply(state, Move.Draw);
        var options =
            from drag in Rules.LegalMoves(drawn)
            where drag.From.Kind == PileKind.Tableau && drag.To.Kind == PileKind.Tableau && Rules.Uncovers(drawn, drag)
            let dragged = Rules.Apply(drawn, drag)
            from up in Rules.LegalMoves(dragged)
            where up.To.Kind == PileKind.Foundation && up.From.Kind != PileKind.Foundation
            select (drag, up);
        return options.Cast<(Move, Move)?>().FirstOrDefault();
    }

    /// <summary>
    /// A short way to get at least two aces and two twos up: play anything that goes up,
    /// otherwise draw from the stock. Null if it takes too many draws in this deal.
    /// </summary>
    private static List<Move>? FoundationPlan(GameState state)
    {
        const int MaxDraws = 8;
        var plan = new List<Move>();
        int draws = 0;
        var current = state;
        while (true)
        {
            var up = Rules.LegalMoves(current).Where(m => m.To.Kind == PileKind.Foundation).Cast<Move?>().FirstOrDefault();
            if (up is { } play)
            {
                plan.Add(play);
                current = Rules.Apply(current, play);
                var upCards = current.Foundations.SelectMany(f => f).ToList();
                if (upCards.Count(c => c.Rank == Rank.Ace) >= 2 && upCards.Count(c => c.Rank == Rank.Two) >= 2)
                    return plan;
                continue;
            }
            if (draws == MaxDraws || !Rules.IsLegal(current, Move.Draw)) return null;
            plan.Add(Move.Draw);
            current = Rules.Apply(current, Move.Draw);
            draws++;
        }
    }

    /// <summary>The play to double-click: the last one from a column if there is one, else the last play.</summary>
    private static int DoubleClickedPlay(List<Move> plan)
    {
        int fromColumn = plan.FindLastIndex(m => m.To.Kind == PileKind.Foundation && m.From.Kind == PileKind.Tableau);
        return fromColumn >= 0 ? fromColumn : plan.FindLastIndex(m => m.To.Kind == PileKind.Foundation);
    }

    /// <summary>
    /// How many cards to draw (at least three, so it reads as clicking through the stock)
    /// before the waste card can be played, and that play.
    /// </summary>
    private static (int Draws, Move Play)? StockSetup(GameState state)
    {
        const int MinDraws = 3, MaxDraws = 8;
        var current = state;
        for (int draws = 1; draws <= MaxDraws && Rules.IsLegal(current, Move.Draw); draws++)
        {
            current = Rules.Apply(current, Move.Draw);
            if (draws < MinDraws) continue;
            var play = Rules.LegalMoves(current).Where(m => m.From.Kind == PileKind.Waste && m.To.Kind == PileKind.Tableau)
                .Cast<Move?>().FirstOrDefault();
            if (play is { } m) return (draws, m);
        }
        return null;
    }

    /// <summary>
    /// A single-card move that builds a run of two or more, followed by a legal move of
    /// that whole run to another column. Prefers a second move that turns a card over.
    /// </summary>
    private static (Move Build, Move RunMove)? RunSetup(GameState state)
    {
        var options =
            from build in Rules.LegalMoves(state)
            where build.Count == 1 && build.From.Kind == PileKind.Tableau && build.To.Kind == PileKind.Tableau
            let middle = Rules.Apply(state, build)
            from runMove in Rules.LegalMoves(middle)
            where runMove.From == build.To && runMove.Count >= 2
            orderby Rules.Uncovers(middle, runMove) descending
            select (build, runMove);
        return options.Cast<(Move, Move)?>().FirstOrDefault();
    }

    /// <summary>A legal move that turns over a face-down card, if this position has one.</summary>
    private static Move? UncoveringMove(GameState state) =>
        Rules.LegalMoves(state).Where(m => m.To.Kind == PileKind.Tableau && Rules.Uncovers(state, m)).Cast<Move?>().FirstOrDefault();

    /// <summary>A face-up top card and a non-empty column it may not be dropped on, as far apart as possible.</summary>
    private static (int From, int Onto) IllegalDrop(GameState state)
    {
        var options =
            from f in Enumerable.Range(0, GameState.TableauColumns)
            where state.Tableau[f].Count > 0 && state.Tableau[f][^1].FaceUp
            from o in Enumerable.Range(0, GameState.TableauColumns)
            where o != f && state.Tableau[o].Count > 0 && !Rules.IsLegal(state, Move.Tableau(f, o))
            orderby Math.Abs(f - o) descending, f
            select (f, o);
        return options.First();
    }

    // ---- Helpers ----

    private static Rect TopRect(TableLayout layout, GameState state, int column) =>
        layout.TableauCardRects(column, state.Tableau[column])[^1];

    /// <summary>A quick click: press and let go on the same spot a moment later.</summary>
    private static void AddClick(List<PointerEvent> events, double at, Point p)
    {
        events.Add(new(at, PointerAction.Down, p));
        events.Add(new(at + 0.1, PointerAction.Up, p));
    }

    /// <summary>Two quick clicks on the same spot. Returns the time of the second press.</summary>
    private static double AddDoubleClick(List<PointerEvent> events, double at, Point p)
    {
        const double Gap = 0.2;
        events.Add(new(at, PointerAction.Down, p));
        events.Add(new(at + 0.07, PointerAction.Up, p));
        events.Add(new(at + Gap, PointerAction.Down, p));
        events.Add(new(at + Gap + 0.07, PointerAction.Up, p));
        return at + Gap;
    }

    /// <summary>
    /// Perform a legal move by hand: press on the bottom card of what moves (near its top
    /// edge, which shows even when cards lie over it), carry it along an arc and let go a
    /// little off its final spot so it visibly settles. Returns the release time.
    /// </summary>
    private static double AddMove(List<PointerEvent> events, double start, GameState state, Move move, TableLayout layout, double seconds = 1.3)
    {
        var (grab, drop) = GrabAndDrop(state, move, layout);
        return AddDrag(events, start, Arc(grab, drop, layout), seconds);
    }

    /// <summary>Where to press to pick up what <paramref name="move"/> moves, and where to let go of it.</summary>
    private static (Point Grab, Point Drop) GrabAndDrop(GameState state, Move move, TableLayout layout)
    {
        Rect source;
        double grabDepth = layout.CardHeight * 0.4;
        if (move.From.Kind == PileKind.Tableau)
        {
            // Press within the strip of the card that shows above the next one, however tightly the column is fanned.
            var rects = layout.TableauCardRects(move.From.Index, state.Tableau[move.From.Index]);
            source = rects[^move.Count];
            double strip = move.Count > 1 ? rects[^(move.Count - 1)].Y - source.Y : layout.CardHeight;
            grabDepth = Math.Min(layout.CardHeight * 0.12, strip * 0.5);
        }
        else
            source = layout.TopCardRect(state, move.From);

        var after = Rules.Apply(state, move);
        var landing = move.To.Kind == PileKind.Tableau
            ? layout.TableauCardRects(move.To.Index, after.Tableau[move.To.Index])[^move.Count]
            : layout.TopCardRect(after, move.To);

        var grab = new Point(source.X + source.Width * 0.5, source.Y + grabDepth);
        var drop = grab + (landing.TopLeft - source.TopLeft) + new Vector(layout.CardWidth * 0.12, layout.CardHeight * 0.08);
        return (grab, drop);
    }

    /// <summary>
    /// A path from <paramref name="a"/> to <paramref name="b"/> that bows upward, like a hand
    /// lifting a card across, but never so high that the card leaves the top of the table.
    /// </summary>
    private static Point[] Arc(Point a, Point b, TableLayout layout)
    {
        double top = Math.Min(a.Y, b.Y) - layout.CardHeight * 0.45;
        var mid = new Point((a.X + b.X) / 2, Math.Max(top, layout.CardHeight * 0.55));
        return [a, mid, b];
    }

    /// <summary>
    /// Press at the first point at <paramref name="start"/>, move along the path once per
    /// frame for <paramref name="seconds"/> (easing in and out), release at the last point.
    /// Returns the release time.
    /// </summary>
    private static double AddDrag(List<PointerEvent> events, double start, IReadOnlyList<Point> path, double seconds)
    {
        events.Add(new(start, PointerAction.Down, path[0]));
        int steps = (int)Math.Round(seconds * FramesPerSecond);
        for (int i = 1; i <= steps; i++)
            events.Add(new(start + (double)i / FramesPerSecond, PointerAction.Move, AlongPath(path, SmoothStep((double)i / steps))));
        double end = start + (double)steps / FramesPerSecond;
        events.Add(new(end, PointerAction.Up, path[^1]));
        return end;
    }

    private static double SmoothStep(double t) => t * t * (3 - 2 * t);

    /// <summary>Point at <paramref name="u"/> (0..1) along a smooth Catmull-Rom curve through all the points.</summary>
    private static Point AlongPath(IReadOnlyList<Point> pts, double u)
    {
        int segments = pts.Count - 1;
        double s = Math.Clamp(u, 0, 1) * segments;
        int i = Math.Min((int)s, segments - 1);
        double t = s - i;

        Point p0 = pts[Math.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Math.Min(i + 2, segments)];
        double t2 = t * t, t3 = t2 * t;
        double Blend(double a, double b, double c, double d) =>
            0.5 * (2 * b + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (-a + 3 * b - 3 * c + d) * t3);
        return new Point(Blend(p0.X, p1.X, p2.X, p3.X), Blend(p0.Y, p1.Y, p2.Y, p3.Y));
    }
}
