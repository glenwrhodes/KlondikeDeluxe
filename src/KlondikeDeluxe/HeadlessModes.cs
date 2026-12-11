using System.Collections.Immutable;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>--check and --frames. Both run offscreen and never create a Window.</summary>
public static class HeadlessModes
{
    /// <summary>Deal used by --check and --frames when no --seed is given, so their output is repeatable.</summary>
    public const int DefaultSeed = 1;

    /// <summary>
    /// What the player's own statistics file looks like on disk (missing, or its size and
    /// last write), so the headless modes can prove they left it alone.
    /// </summary>
    private static (bool Exists, long Length, DateTime Written) PlayerStatsFile()
    {
        var file = new FileInfo(FileStatsStore.DefaultPath);
        return file.Exists ? (true, file.Length, file.LastWriteTimeUtc) : (false, 0, default);
    }

    public static int RunCheck(int seed)
    {
        try
        {
            var statsFile = PlayerStatsFile();
            int result = RunAllChecks(seed);
            if (result == 0 && PlayerStatsFile() != statsFile)
                return Fail($"the player's statistics file was touched: {FileStatsStore.DefaultPath}");
            return result;
        }
        catch (Exception ex)
        {
            return Fail(ex.ToString());
        }
    }

    private static int RunAllChecks(int seed)
    {
        try
        {
            var total = System.Diagnostics.Stopwatch.StartNew();
            var game = GameState.Deal(seed);
            if (game.AllCards().Distinct().Count() != Deck.Size)
                return Fail("the deal does not hold 52 different cards");

            var frame = OffscreenRenderer.Render(new TableView { State = game });
            var size = new Size(frame.PixelWidth, frame.PixelHeight);
            var layout = new TableLayout(size);

            // Felt in the left margin must be green: proves the felt drew.
            var felt = ReadPixel(frame, new Point(12, size.Height / 2));
            if (!(felt.G > felt.R + 30 && felt.G > felt.B + 30))
                return Fail($"table felt is not green (got {felt})");

            // Stock: a navy card back.
            var stock = ReadPixel(frame, CardPainter.DesignToTarget(layout.StockRect, new Point(40, 175)));
            if (!IsNavy(stock))
                return Fail($"stock is not a card back (got {stock})");

            // Waste and foundations are empty: their centres show darkened felt, not a card.
            foreach (var (name, rect) in new[] { ("waste", layout.WasteRect), ("foundation 1", layout.FoundationRect(0)) })
            {
                var empty = ReadPixel(frame, CardPainter.DesignToTarget(rect, new Point(40, 175)));
                if (!(empty.G > empty.R + 20 && empty.G > empty.B + 20))
                    return Fail($"{name} slot is not an empty outline on felt (got {empty})");
            }

            // Column 7: bottom card face down (navy strip at its top), top card face up (ivory).
            var column = game.Tableau[^1];
            var rects = layout.TableauCardRects(GameState.TableauColumns - 1, column);
            var hidden = ReadPixel(frame, CardPainter.DesignToTarget(rects[0], new Point(125, 12)));
            if (!IsNavy(hidden))
                return Fail($"face-down card in column 7 is not a card back (got {hidden})");
            var top = ReadPixel(frame, CardPainter.DesignToTarget(rects[^1], new Point(5, 175)));
            if (!(top.R > 200 && top.G > 200 && top.B > 180))
                return Fail($"top card of column 7 is not face up (got {top})");

            foreach (bool cached in new[] { false, true })
                if (CheckDrag(game, cached) is { } dragProblem)
                    return Fail(dragProblem + (cached ? " (recording path, cached table layer)" : " (window path)"));

            if (CheckStock(game) is { } stockProblem)
                return Fail(stockProblem);

            if (CheckWin() is { } winProblem)
                return Fail(winProblem);

            if (CheckUndo(game) is { } undoProblem)
                return Fail(undoProblem);

            if (CheckStatus(game) is { } statusProblem)
                return Fail(statusProblem);

            if (CheckStats(game) is { } statsProblem)
                return Fail(statsProblem);

            var hintTimer = System.Diagnostics.Stopwatch.StartNew();
            Hint.Find(game);
            long hintMs = hintTimer.ElapsedMilliseconds;
            if (CheckHint(game) is { } hintProblem)
                return Fail(hintProblem);

            if (CheckAuto(game) is { } autoProblem)
                return Fail(autoProblem);

            // How long each part takes, so a slow build machine shows where the time goes.
            double checksSeconds = total.Elapsed.TotalSeconds;
            var scripts = new List<string>();
            var scriptTimes = new List<string>();
            foreach (var name in FrameScripts.Names)
            {
                var scriptTimer = System.Diagnostics.Stopwatch.StartNew();
                if (CheckScript(name, out var film) is { } scriptProblem)
                    return Fail($"script '{name}': {scriptProblem}");
                scripts.Add(name);
                scriptTimes.Add($"{name} {scriptTimer.Elapsed.TotalSeconds:F1} (game #{film.Seed}, {film.Seconds:F1} s of film)");
            }

            if (Application.Current.Windows.Count != 0)
                return Fail("a window was created in check mode");

            ConsoleOutput.Line($"check ok: dealt game #{seed} and rendered {frame.PixelWidth}x{frame.PixelHeight} offscreen; " +
                $"felt {felt}, stock {stock}, face-down {hidden}, face-up {top}; drag picks up, carries and returns home; " +
                $"stock clicks through all {game.Stock.Count} cards and turns the waste back over; " +
                $"double-clicking the last king up wins, the cards cascade off leaving trails, then the banner, and a click deals again; " +
                $"UNDO takes a draw back; " +
                $"the status panel counts moves and undos, times the game from the first move to the win, and NEW starts it again; " +
                $"statistics count a game given up as a loss and a win with its time and moves, take an undone win back off, and STATS shows them; " +
                $"the player's own statistics file was left alone; " +
                $"HINT lights a legal move (found in {hintMs} ms) and says when there are none; " +
                $"AUTO waits for every card to be face up, then finishes the game; " +
                $"scripts end where expected: {string.Join(", ", scripts)}");
            ConsoleOutput.Line($"check took {total.Elapsed.TotalSeconds:F0} s: table checks {checksSeconds:F1} s; scripts (s): {string.Join("; ", scriptTimes)}");
            return 0;
        }
        catch (Exception ex)
        {
            return Fail(ex.ToString());
        }
    }

    /// <summary>
    /// Drives a drag on column 1 through the same pointer methods the mouse uses, on a manual clock,
    /// and checks the pictures: the card leaves its column, follows the pointer, and slides back home.
    /// Returns a problem description, or null if all is well.
    /// </summary>
    private static string? CheckDrag(GameState game, bool cachedLayer)
    {
        var clock = new ManualClock();
        var view = new TableView { State = game, Clock = clock, StaticLayerScale = cachedLayer ? 1 : null };
        var size = new Size(OffscreenRenderer.FrameWidth, OffscreenRenderer.FrameHeight);
        var layout = new TableLayout(size);
        var home = layout.TableauCardRects(0, game.Tableau[0])[^1];  // column 1 holds a single card
        var homeSample = CardPainter.DesignToTarget(home, new Point(5, 175));
        OffscreenRenderer.Render(view);

        var grab = new Point(home.X + home.Width / 2, home.Y + home.Height / 2);
        var carry = new Vector(layout.CardWidth * 2.5, layout.CardHeight * 1.6);
        view.PointerDown(grab);
        clock.Now = 0.2;
        view.PointerMove(grab + carry);
        var held = Snapshot(view);
        var carried = CardPainter.DesignToTarget(Rect.Offset(home, carry), new Point(125, 175));
        if (!view.IsAnimating) return "pressing on column 1's top card did not pick it up";
        if (IsIvory(ReadPixel(held, homeSample))) return "a held card still shows in its column";
        if (IsFelt(ReadPixel(held, carried)))
            return $"the held card is not under the pointer (felt showing: {ReadPixel(held, carried)})";

        view.PointerUp(grab + carry);
        clock.Now = 0.2 + DragController.SettleSeconds + 0.05;
        var settled = Snapshot(view);
        if (view.IsAnimating) return "the released card never finished sliding home";
        if (!IsIvory(ReadPixel(settled, homeSample))) return "the released card did not come back to its column";
        return null;
    }

    /// <summary>
    /// Clicks the stock until it is empty, checking each drawn card lands face up on the
    /// waste, then clicks the empty spot and checks the waste turns back over into the stock
    /// in its original order. Returns a problem description, or null if all is well.
    /// </summary>
    private static string? CheckStock(GameState game)
    {
        var clock = new ManualClock();
        var view = new TableView { State = game, Clock = clock };
        var layout = new TableLayout(new Size(OffscreenRenderer.FrameWidth, OffscreenRenderer.FrameHeight));
        OffscreenRenderer.Render(view);
        var click = new Point(layout.StockRect.X + layout.CardWidth / 2, layout.StockRect.Y + layout.CardHeight / 2);
        var stockSample = CardPainter.DesignToTarget(layout.StockRect, new Point(40, 175));
        var wasteSample = CardPainter.DesignToTarget(layout.WasteRect, new Point(5, 175));

        void Click()
        {
            view.PointerDown(click);
            view.PointerUp(click);
            clock.Now += TableView.DealSeconds + 0.05;
        }

        for (int drawn = 1; drawn <= game.Stock.Count; drawn++)
        {
            Click();
            if (view.State!.Waste.Count != drawn || view.State.Waste[^1] != game.Stock[^drawn])
                return $"click {drawn} on the stock did not turn {game.Stock[^drawn]} onto the waste";
        }
        if (view.IsAnimating) return "a drawn card never finished landing on the waste";
        var emptied = Snapshot(view);
        if (!IsIvory(ReadPixel(emptied, wasteSample))) return "the waste does not show a face-up card";
        if (!IsFelt(ReadPixel(emptied, stockSample))) return $"the empty stock still shows a card (got {ReadPixel(emptied, stockSample)})";

        Click();
        if (view.State!.Waste.Count != 0 || !view.State.Stock.SequenceEqual(game.Stock))
            return "clicking the empty stock did not turn the waste back over in its original order";
        if (view.IsAnimating) return "the waste never finished turning back over";
        var restored = Snapshot(view);
        if (!IsNavy(ReadPixel(restored, stockSample))) return "the turned-over stock does not show a card back";
        if (!IsFelt(ReadPixel(restored, CardPainter.DesignToTarget(layout.WasteRect, new Point(40, 175)))))
            return "the waste still shows a card after turning it over";
        return null;
    }

    /// <summary>
    /// Clicks AUTO on a fresh deal (nothing happens), then in a game one card from won, and
    /// checks the last card flies up and the cascade follows once it lands. Returns a problem
    /// description, or null if all is well.
    /// </summary>
    private static string? CheckAuto(GameState game)
    {
        var clock = new ManualClock();
        var view = new TableView { State = game, Clock = clock };
        var layout = new TableLayout(new Size(OffscreenRenderer.FrameWidth, OffscreenRenderer.FrameHeight));
        OffscreenRenderer.Render(view);
        var button = layout.AutoButtonRect;
        var press = new Point(button.X + button.Width / 2, button.Y + button.Height / 2);

        view.PointerDown(press);
        view.PointerUp(press);
        if (view.IsAutoCompleting || view.State != game) return "AUTO did something with face-down cards still on the table";

        view.State = FrameScripts.OneKingFromWon(0);
        view.PointerDown(press);
        view.PointerUp(press);
        if (!view.IsAutoCompleting) return "AUTO did not start in a game one card from won";
        clock.Now = TableView.AutoStartDelay + TableView.AutoFlySeconds / 2;
        if (!Rules.IsWon(view.State!) || !view.IsAnimating) return "the last card is not on its way up halfway through auto-complete";
        double landed = TableView.AutoStartDelay + TableView.AutoFlySeconds;
        if (view.CascadeStartsAt is not { } starts || Math.Abs(starts - (landed + TableView.CascadePause)) > 1e-9)
            return "the cascade is not timed to follow the last card landing after auto-complete";
        return null;
    }

    /// <summary>
    /// Sets up a game one card from won (the king of clubs alone in column 1), double-clicks
    /// the king, and checks it flies up and lands; then the cascade: cards leave the
    /// foundations and leave trails, the win banner shows only once it is over, and a click
    /// deals the next game. Returns a problem description, or null if all is well.
    /// </summary>
    private static string? CheckWin()
    {
        var almost = FrameScripts.OneKingFromWon(0);

        var clock = new ManualClock();
        var view = new TableView { State = almost, Clock = clock, NextSeed = won => 77 };
        var size = new Size(OffscreenRenderer.FrameWidth, OffscreenRenderer.FrameHeight);
        var layout = new TableLayout(size);
        OffscreenRenderer.Render(view);
        var bannerSample = new Point(size.Width * 0.315, size.Height * 0.5);   // inside the banner's left end, clear of its text
        if (IsNavy(ReadPixel(Snapshot(view), bannerSample))) return "the win banner shows before the game is won";

        var rect = layout.TableauCardRects(0, almost.Tableau[0])[^1];
        var at = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        view.PointerDown(at);
        clock.Now = 0.07;
        view.PointerUp(at);
        clock.Now = 0.2;
        view.PointerDown(at);
        view.PointerUp(at);
        if (!Rules.IsWon(view.State!)) return "double-clicking the last king did not send it up";

        clock.Now = 0.2 + DragController.SendSeconds / 2;
        if (IsNavy(ReadPixel(Snapshot(view), bannerSample))) return "the win banner shows while the last card is still flying";

        clock.Now = 0.2 + DragController.SendSeconds + 0.05;
        var won = Snapshot(view);
        if (!IsIvory(ReadPixel(won, CardPainter.DesignToTarget(layout.FoundationRect(2), new Point(5, 175)))))
            return "the king did not land on the clubs foundation";
        if (IsNavy(ReadPixel(won, bannerSample))) return "the win banner shows before the cascade";
        if (view.CascadeStartsAt is not { } starts || view.CascadeEndsAt is not { } ends)
            return "no cascade after the win";
        if (Math.Abs(starts - (0.2 + DragController.SendSeconds + TableView.CascadePause)) > 1e-9)
            return "the cascade does not start a moment after the last card lands";

        clock.Now = ends - 0.01;
        Snapshot(view);
        if (!view.IsAnimating) return "the cascade stopped before its end";

        clock.Now = ends + 0.05;
        var over = Snapshot(view);
        if (view.IsAnimating) return "the cascade never finished";
        if (!IsNavy(ReadPixel(over, bannerSample))) return $"no win banner after the cascade (got {ReadPixel(over, bannerSample)})";
        var trail = ReadPixel(over, CardPainter.DesignToTarget(view.LastCascadeCopy!.Value, new Point(5, 175)));
        if (!IsIvory(trail)) return $"the cascading cards left no trail on the felt (got {trail})";
        if (!view.CanUndo) return "the won game has no moves to undo";
        if (view.Undo()) return "UNDO took a move back after the cascade";

        view.PointerDown(new Point(size.Width / 2, size.Height * 0.8));
        view.PointerUp(new Point(size.Width / 2, size.Height * 0.8));
        if (view.State!.Seed != 77 || Rules.IsWon(view.State) || view.CascadeStartsAt is not null)
            return "a click after the cascade did not deal the next game";
        return null;
    }

    /// <summary>
    /// Clicks UNDO on a fresh deal (nothing happens), draws a card, then clicks UNDO again and
    /// checks the card goes back onto the stock and the waste is empty once it has landed.
    /// Returns a problem description, or null if all is well.
    /// </summary>
    private static string? CheckUndo(GameState game)
    {
        var clock = new ManualClock();
        var view = new TableView { State = game, Clock = clock };
        var layout = new TableLayout(new Size(OffscreenRenderer.FrameWidth, OffscreenRenderer.FrameHeight));
        OffscreenRenderer.Render(view);
        var undo = layout.UndoButtonRect;
        var undoAt = new Point(undo.X + undo.Width / 2, undo.Y + undo.Height / 2);
        var stockAt = new Point(layout.StockRect.X + layout.CardWidth / 2, layout.StockRect.Y + layout.CardHeight / 2);

        void Click(Point p, double wait)
        {
            view.PointerDown(p);
            view.PointerUp(p);
            clock.Now += wait;
        }

        // Faded (felt shows through) until there is a move to undo, solid navy after.
        var buttonSample = new Point(undo.X + undo.Width * 0.1, undo.Y + undo.Height / 2);
        if (IsNavy(ReadPixel(Snapshot(view), buttonSample))) return "the UNDO button is lit before any move was made";
        Click(undoAt, 0.5);
        if (view.State != game || view.IsAnimating) return "UNDO did something before any move was made";

        Click(stockAt, TableView.DealSeconds + 0.05);
        if (!view.CanUndo) return "a draw from the stock can't be undone";
        if (!IsNavy(ReadPixel(Snapshot(view), buttonSample))) return "no lit UNDO button in the right margin after a move";
        Click(undoAt, 0.1);
        if (!view.State!.Stock.SequenceEqual(game.Stock) || !view.State.Waste.IsEmpty)
            return "UNDO did not put the drawn card back on the stock";
        if (!view.IsAnimating) return "the undone card did not fly back to the stock";
        clock.Now += TableView.DealSeconds;
        var done = Snapshot(view);
        if (view.IsAnimating) return "the undone card never landed on the stock";
        if (!IsFelt(ReadPixel(done, CardPainter.DesignToTarget(layout.WasteRect, new Point(40, 175)))))
            return "the waste still shows a card after undoing the draw";
        if (!IsNavy(ReadPixel(done, CardPainter.DesignToTarget(layout.StockRect, new Point(40, 175)))))
            return "the stock does not show a card back after undoing the draw";
        if (view.CanUndo) return "UNDO is still offered with every move taken back";
        return null;
    }

    /// <summary>
    /// The status panel and NEW: the panel shows in the left margin; the clock waits for the
    /// first move, then runs; moves and undos both count; winning stops the clock and undoing
    /// the win starts it again; NEW deals the next game with the counters back at zero.
    /// Returns a problem description, or null if all is well.
    /// </summary>
    private static string? CheckStatus(GameState game)
    {
        var clock = new ManualClock();
        var view = new TableView { State = game, Clock = clock, NextSeed = _ => 99 };
        var layout = new TableLayout(new Size(OffscreenRenderer.FrameWidth, OffscreenRenderer.FrameHeight));
        OffscreenRenderer.Render(view);
        GameState? dealt = null;
        view.NewGameDealt += next => dealt = next;

        void Click(Point p, double wait)
        {
            view.PointerDown(p);
            view.PointerUp(p);
            clock.Now += wait;
        }
        static Point Centre(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

        var status = layout.StatusRect;
        if (!IsNavy(ReadPixel(Snapshot(view), new Point(status.X + status.Width * 0.08, status.Y + status.Height * 0.45))))
            return "no status panel in the left margin";

        clock.Now += 3;
        if (view.MovesMade != 0 || view.ElapsedSeconds != 0 || view.ClockRunning)
            return "the clock or the move counter started before the first move";

        double firstMove = clock.Now;
        Click(Centre(layout.StockRect), TableView.DealSeconds + 0.05);
        if (view.MovesMade != 1 || !view.ClockRunning) return $"a draw did not count as a move and start the clock (moves {view.MovesMade})";
        clock.Now += 5;
        if (Math.Abs(view.ElapsedSeconds - (clock.Now - firstMove)) > 1e-9) return $"the clock shows {view.ElapsedSeconds:0.00} s, not the time since the first move";
        Click(Centre(layout.UndoButtonRect), TableView.DealSeconds + 0.05);
        if (view.MovesMade != 2) return $"UNDO did not count as a move (moves {view.MovesMade})";

        // Winning stops the clock; taking the winning move back starts it again from there.
        view.State = FrameScripts.OneKingFromWon(5);
        Click(Centre(layout.StockRect), 1);   // nothing to draw: not a move, and the clock stays stopped
        if (view.MovesMade != 0 || view.ClockRunning) return "a click on an empty stock and waste counted as a move";
        var king = layout.TableauCardRects(0, view.State!.Tableau[0])[^1];
        var kingAt = new Point(king.X + king.Width / 2, king.Y + king.Height * 0.55);
        Click(kingAt, 0.1);
        Click(kingAt, 0.1);
        if (!Rules.IsWon(view.State!)) return "double-clicking the last king did not win";
        double atWin = view.ElapsedSeconds;
        if (view.ClockRunning) return "the clock still runs after the win";
        clock.Now += 0.2;
        if (view.ElapsedSeconds != atWin) return "the clock moved on after the win";
        Click(Centre(layout.UndoButtonRect), 0.3);
        if (!view.ClockRunning || Math.Abs(view.ElapsedSeconds - (atWin + 0.3)) > 1e-9)
            return "undoing the winning move did not start the clock again from where it stopped";

        // NEW deals the next game, with everything back at zero.
        Click(Centre(layout.NewButtonRect), 0.1);
        if (view.State?.Seed != 99 || dealt?.Seed != 99) return "NEW did not deal the next game";
        if (view.MovesMade != 0 || view.ElapsedSeconds != 0 || view.ClockRunning) return "NEW did not set the moves and the clock back to zero";
        if (view.CanUndo) return "UNDO is offered straight after NEW";
        return null;
    }

    /// <summary>
    /// Statistics, on an in-memory store: a table left to itself keeps them in memory; a game
    /// given up before any move doesn't count, one given up after a move is a loss; STATS opens
    /// the panel and the next click only closes it; a win is recorded with its time and moves,
    /// comes back off if the winning move is undone, and a new deal after a win adds no loss.
    /// Returns a problem description, or null if all is well.
    /// </summary>
    private static string? CheckStats(GameState game)
    {
        if (new TableView().Stats is not MemoryStatsStore) return "a table keeps its statistics outside memory without being told to";

        var clock = new ManualClock();
        var store = new MemoryStatsStore();
        var view = new TableView { State = game, Clock = clock, Stats = store, NextSeed = s => s.Seed + 1 };
        var layout = new TableLayout(new Size(OffscreenRenderer.FrameWidth, OffscreenRenderer.FrameHeight));
        OffscreenRenderer.Render(view);

        void Click(Point p, double wait)
        {
            view.PointerDown(p);
            view.PointerUp(p);
            clock.Now += wait;
        }
        static Point Centre(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
        var stock = Centre(layout.StockRect);
        var newGame = Centre(layout.NewButtonRect);

        Click(newGame, 0.3);
        if (store.Load() != Statistics.Empty) return "a game given up before any move counted";
        Click(stock, TableView.DealSeconds + 0.05);
        Click(newGame, 0.3);
        if (store.Load() is not { GamesPlayed: 1, GamesWon: 0, CurrentStreak: 0 }) return $"a game given up after a move did not count as a loss ({store.Load()})";
        var afterLoss = store.Load();

        // STATS opens the panel over the table; the next click only closes it.
        Click(Centre(layout.StatsButtonRect), 0.3);
        var panel = layout.StatsPanelRect;
        var panelSample = new Point(panel.X + panel.Width * 0.03, panel.Y + panel.Height * 0.5);
        if (!view.StatsShowing || !IsNavy(ReadPixel(Snapshot(view), panelSample))) return "STATS did not open the statistics panel";
        var underneath = view.State;
        Click(stock, 0.3);
        if (view.StatsShowing || view.State != underneath) return "a click on the open statistics panel did more than close it";
        if (IsNavy(ReadPixel(Snapshot(view), panelSample))) return "the statistics panel still shows after it was closed";

        // A win from a game under way (20 moves, 100 seconds in): counted with its time and moves.
        view.StartFrom(FrameScripts.OneKingFromWon(3), movesMade: 20, secondsPlayed: 100);
        var king = layout.TableauCardRects(0, view.State!.Tableau[0])[^1];
        var kingAt = new Point(king.X + king.Width / 2, king.Y + king.Height * 0.55);
        void DoubleClickKing()
        {
            Click(kingAt, 0.1);
            Click(kingAt, 0.1);
        }
        DoubleClickKing();
        if (!Rules.IsWon(view.State!)) return "double-clicking the last king did not win";
        var won = store.Load();
        if (won is not { GamesPlayed: 2, GamesWon: 1, CurrentStreak: 1, BestStreak: 1, FewestMoves: 21 } || won.BestTimeSeconds is not (> 100 and < 101))
            return $"the win was not recorded with its time and moves ({won})";

        // Undone before the cascade: the win comes off. Won again: it goes back on, with the undo and the second win counted as moves.
        Click(Centre(layout.UndoButtonRect), 0.6);
        if (store.Load() != afterLoss) return $"undoing the winning move did not take the win back off ({store.Load()})";
        DoubleClickKing();
        if (store.Load() is not { GamesPlayed: 2, GamesWon: 1, FewestMoves: 23 }) return $"winning again after an undo was not recorded ({store.Load()})";
        var final = store.Load();
        Click(newGame, 0.3);
        if (store.Load() != final) return "dealing a new game after a win counted a loss";
        return null;
    }

    /// <summary>
    /// Clicks HINT on the deal and checks a legal move glows gold, and that the glow goes
    /// when a card is touched. Then, in a position where nothing can move, checks HINT shows
    /// "no moves left" instead. Returns a problem description, or null if all is well.
    /// </summary>
    private static string? CheckHint(GameState game)
    {
        var clock = new ManualClock();
        var view = new TableView { State = game, Clock = clock };
        var layout = new TableLayout(new Size(OffscreenRenderer.FrameWidth, OffscreenRenderer.FrameHeight));
        OffscreenRenderer.Render(view);
        var button = layout.HintButtonRect;
        var press = new Point(button.X + button.Width / 2, button.Y + button.Height / 2);

        view.PointerDown(press);
        view.PointerUp(press);
        clock.Now = TableView.GlowPulseSeconds;   // a full pulse in: at its brightest
        if (view.CurrentHint is not { } hint) return "HINT showed nothing on a fresh deal";
        if (!Rules.IsLegal(game, hint)) return $"HINT suggested an illegal move, {hint}";

        // The glow's crisp line runs just outside the top edge of the card (or run) to move.
        var source = hint.From.Kind == PileKind.Tableau
            ? layout.TableauCardRects(hint.From.Index, game.Tableau[hint.From.Index])[^hint.Count]
            : layout.TopCardRect(game, hint.From);
        double u = layout.CardWidth / 160;
        var onGlow = new Point(source.X + source.Width / 2, source.Y - TableView.GlowOffset * u);
        var glow = ReadPixel(Snapshot(view), onGlow);
        if (!(glow.R > 190 && glow.G > 160 && glow.B < 150)) return $"the hinted card does not glow gold (got {glow})";

        view.PointerDown(new Point(12, 12));   // bare felt
        view.PointerUp(new Point(12, 12));
        if (view.CurrentHint is not null) return "the hint kept glowing after a press on the table";
        if (!IsFelt(ReadPixel(Snapshot(view), onGlow))) return "the hint glow did not go away";

        // Nothing can move: 5♥ and 9♣ have nowhere to go, nor has the stock's 3♦.
        static ImmutableList<TableauCard> Column(Card hidden, Card top) =>
            [new TableauCard(hidden, FaceUp: false), new TableauCard(top, FaceUp: true)];
        var stuck = new GameState(0, [new Card(Rank.Three, Suit.Diamonds)], [],
            Enumerable.Repeat(ImmutableList<Card>.Empty, GameState.FoundationCount).ToImmutableArray(),
            Enumerable.Range(0, GameState.TableauColumns).Select(c => c switch
            {
                0 => Column(new Card(Rank.Ace, Suit.Spades), new Card(Rank.Five, Suit.Hearts)),
                1 => Column(new Card(Rank.Two, Suit.Spades), new Card(Rank.Nine, Suit.Clubs)),
                _ => ImmutableList<TableauCard>.Empty,
            }).ToImmutableArray());
        view.State = stuck;
        clock.Now = 1;
        view.PointerDown(press);
        view.PointerUp(press);
        clock.Now = 1.4;
        if (!view.ShowingNoMoves) return "HINT did not say \"no moves left\" in a position where nothing can move";
        var plaque = layout.MessageRect;
        if (!IsNavy(ReadPixel(Snapshot(view), new Point(plaque.X + plaque.Width * 0.04, plaque.Y + plaque.Height / 2))))
            return "no \"no moves left\" plaque on the table";

        // As in the window: the search runs in the background and the glow arrives when it is done.
        var windowed = new TableView { State = game, Clock = new ManualClock(), FindHintsInBackground = true };
        OffscreenRenderer.Render(windowed);
        windowed.PointerDown(press);
        windowed.PointerUp(press);
        if (!PumpUntil(() => windowed.CurrentHint is not null, seconds: 10))
            return "a hint searched for in the background never showed";
        if (windowed.CurrentHint != hint) return $"the background search hinted {windowed.CurrentHint}, not {hint}";
        return null;
    }

    /// <summary>Lets the dispatcher run queued work (like a finished background search) until <paramref name="done"/>, or time runs out.</summary>
    private static bool PumpUntil(Func<bool> done, double seconds)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (!done() && timer.Elapsed.TotalSeconds < seconds)
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Background, () => frame.Continue = false);
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            System.Threading.Thread.Sleep(5);
        }
        return done();
    }

    /// <summary>
    /// Replays a script on its own deal through the pointer methods, without saving frames,
    /// and checks the game ends in the position the script promises, with nothing still moving.
    /// </summary>
    /// <param name="film">The deal the script plays without --seed, and how long its recording runs.</param>
    private static string? CheckScript(string name, out (int Seed, double Seconds) film)
    {
        var game = GameState.Deal(FrameScripts.PreferredSeed(name) ?? DefaultSeed);
        var clock = new ManualClock();
        var view = new TableView { State = game, Clock = clock, NextSeed = won => won.Seed + 1 };
        OffscreenRenderer.Render(view);
        var script = FrameScripts.Build(name, game, new TableLayout(view.RenderSize));
        script.Prepare(view);
        film = (game.Seed, (double)script.FrameCount / FrameScripts.FramesPerSecond);

        Play(view, clock, script, onFrame: null);
        clock.Now = script.Duration;
        if (view.IsAnimating) return "still animating when the script ends";
        if (view.State!.Describe() != script.Expected.Describe())
            return $"ended in the wrong position.{Environment.NewLine}Expected:{Environment.NewLine}{script.Expected.Describe()}" +
                $"{Environment.NewLine}Got:{Environment.NewLine}{view.State.Describe()}";
        // Statistics: the same, allowing the time to differ by the frame the click fell on.
        if (script.ExpectedStats is { } expected && view.Stats.Load() is var got
            && (got with { BestTimeSeconds = null } != expected with { BestTimeSeconds = null }
                || Math.Abs((got.BestTimeSeconds ?? -1) - (expected.BestTimeSeconds ?? -1)) > 1.0 / FrameScripts.FramesPerSecond + 1e-9))
            return $"ended with the wrong statistics: expected {expected}, got {got}";
        return null;
    }

    private static BitmapSource Snapshot(TableView view)
    {
        view.InvalidateVisual();
        return OffscreenRenderer.Render(view);
    }

    public static int RunFrames(string directory, int scale, int? requestedSeed, string? scriptName)
    {
        try
        {
            if (scriptName is not null && !FrameScripts.Exists(scriptName))
            {
                ConsoleOutput.Error($"Unknown script '{scriptName}'. Scripts: {string.Join(", ", FrameScripts.Names)}");
                return 2;
            }

            // Without --seed, a script plays the first deal it can perform in.
            int seed = requestedSeed ?? (scriptName is null ? null : FrameScripts.PreferredSeed(scriptName)) ?? DefaultSeed;
            var game = GameState.Deal(seed);
            if (scriptName is not null && !FrameScripts.Suits(scriptName, game))
            {
                ConsoleOutput.Error($"Script '{scriptName}' can't be performed in game #{seed}. " +
                    $"Leave --seed out to use game #{FrameScripts.PreferredSeed(scriptName)}.");
                return 2;
            }
            Directory.CreateDirectory(directory);
            var faceUp = string.Join(" ", game.Tableau.Select(c => c[^1].Card));

            if (scriptName is null)
            {
                var path = FramePath(directory, 1);
                var frame = OffscreenRenderer.Render(new TableView { State = game }, scale: scale);
                OffscreenRenderer.SavePng(frame, path);
                ConsoleOutput.Line($"frames: game #{seed} (face up: {faceUp}), wrote 1 frame ({frame.PixelWidth}x{frame.PixelHeight}) to {path}");
                return 0;
            }

            var timer = System.Diagnostics.Stopwatch.StartNew();
            var statsFile = PlayerStatsFile();
            int written = RecordScript(directory, scale, game, scriptName);
            if (PlayerStatsFile() != statsFile)
                return Fail($"the recording touched the player's statistics file: {FileStatsStore.DefaultPath}");
            ConsoleOutput.Line($"frames: game #{seed} (face up: {faceUp}), script '{scriptName}': wrote {written} frames " +
                $"({(double)written / FrameScripts.FramesPerSecond:F2} s at {FrameScripts.FramesPerSecond} fps) to {Path.GetFullPath(directory)} " +
                $"in {timer.Elapsed.TotalSeconds:F0} s");
            return 0;
        }
        catch (Exception ex)
        {
            return Fail(ex.ToString());
        }
    }

    /// <summary>
    /// Plays a script into a table view on a manual clock, one frame every 1/60 s, feeding each
    /// pointer event through the same methods the mouse handlers call, and saves every frame.
    /// </summary>
    private static int RecordScript(string directory, int scale, GameState game, string scriptName)
    {
        // Old frames from a longer recording would otherwise be mixed into this one.
        foreach (var old in Directory.EnumerateFiles(directory, "frame_*.png"))
            File.Delete(old);

        var clock = new ManualClock();
        var view = new TableView { State = game, Clock = clock, StaticLayerScale = scale, NextSeed = won => won.Seed + 1 };
        var size = new Size(OffscreenRenderer.FrameWidth, OffscreenRenderer.FrameHeight);
        var script = FrameScripts.Build(scriptName, game, new TableLayout(size));
        script.Prepare(view);
        OffscreenRenderer.Render(view);  // lay the view out before the first pointer event

        // PNG encoding is the slowest part of a frame, so it runs on background threads,
        // with a cap on how many finished frames can wait in memory.
        var saving = new Queue<Task>();
        int maxSaving = Math.Max(2, Environment.ProcessorCount / 2);

        Play(view, clock, script, onFrame: frame =>
        {
            view.InvalidateVisual();
            var bitmap = OffscreenRenderer.Render(view, scale: scale);   // frozen, so safe to hand to another thread
            var path = FramePath(directory, frame + 1);
            saving.Enqueue(Task.Run(() => OffscreenRenderer.SavePng(bitmap, path)));
            if (saving.Count >= maxSaving)
                saving.Dequeue().Wait();
        });
        Task.WaitAll(saving.ToArray());
        return script.FrameCount;
    }

    /// <summary>
    /// Steps the clock one frame (1/60 s) at a time through the script, feeding each pointer
    /// event to the view through the same methods the mouse handlers call, then calls
    /// <paramref name="onFrame"/> with the frame number.
    /// </summary>
    private static void Play(TableView view, ManualClock clock, FrameScript script, Action<int>? onFrame)
    {
        int next = 0;
        for (int frame = 0; frame < script.FrameCount; frame++)
        {
            clock.Now = (double)frame / FrameScripts.FramesPerSecond;
            while (next < script.Events.Count && script.Events[next].Time <= clock.Now + 1e-9)
            {
                var e = script.Events[next++];
                switch (e.Action)
                {
                    case PointerAction.Down: view.PointerDown(e.Position); break;
                    case PointerAction.Move: view.PointerMove(e.Position); break;
                    case PointerAction.Up: view.PointerUp(e.Position); break;
                }
            }
            onFrame?.Invoke(frame);
        }
    }

    private static string FramePath(string directory, int number) =>
        Path.GetFullPath(Path.Combine(directory, $"frame_{number:D5}.png"));

    private static bool IsIvory(Color c) => c.R > 200 && c.G > 200 && c.B > 180;

    private static bool IsFelt(Color c) => c.G > c.R + 20 && c.G > c.B + 20;

    private static bool IsNavy(Color c) => c.B > c.R + 15 && c.B > c.G && c.B < 140;

    private static Color ReadPixel(BitmapSource bmp, Point p)
    {
        int x = (int)p.X, y = (int)p.Y;
        var px = new byte[4];
        bmp.CopyPixels(new Int32Rect(x, y, 1, 1), px, 4, 0);
        return Color.FromArgb(px[3], px[2], px[1], px[0]);
    }

    private static int Fail(string message)
    {
        ConsoleOutput.Error($"check failed: {message}");
        return 1;
    }
}
