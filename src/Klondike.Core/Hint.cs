namespace Klondike.Core;

/// <summary>
/// The move to suggest when the player asks for a hint. In order:
/// <list type="number">
/// <item>the first move of a winning line, if the search finds one quickly;</item>
/// <item>otherwise the most promising of <see cref="WinningLine.UsefulMoves"/> (never a move that
///   just shuffles cards between columns, nor a card taken back down from a foundation);</item>
/// <item>otherwise drawing from the stock (or turning the waste back over), but only if going
///   through the stock would bring up a card that can be played.</item>
/// </list>
/// Null means there is nothing left that helps: no moves left.
/// </summary>
public static class Hint
{
    /// <summary>
    /// How many positions the search may look at before falling back to the simpler rules:
    /// enough to solve most deals once a few cards are out, and quick enough for a button.
    /// </summary>
    public const int DefaultBudget = 10_000;

    public static Move? Find(GameState state, int budget = DefaultBudget)
    {
        if (Rules.IsWon(state)) return null;

        if (WinningLine.Find(state, budget) is { Count: > 0 } line)
            return line[0];

        var useful = WinningLine.UsefulMoves(state);
        foreach (var move in useful)
            if (!IsStockMove(move))
                return move;
        foreach (var move in useful)
            if (IsStockMove(move))
                return StockHasAPlay(state) ? move : null;
        return null;
    }

    private static bool IsStockMove(Move m) => m.From.Kind == PileKind.Stock || m.To.Kind == PileKind.Stock;

    /// <summary>
    /// Goes once round the stock (drawing every card, turning the waste back over, and
    /// drawing again up to where it started) and says whether any card it turns up can be played.
    /// </summary>
    private static bool StockHasAPlay(GameState state)
    {
        int laps = state.Stock.Count + state.Waste.Count + 1;
        var current = state;
        for (int i = 0; i < laps; i++)
        {
            var move = Rules.IsLegal(current, Move.Draw) ? Move.Draw : Move.Recycle(current.Waste.Count);
            if (!Rules.IsLegal(current, move)) return false;
            current = Rules.Apply(current, move);
            if (WinningLine.UsefulMoves(current).Any(m => m.From.Kind == PileKind.Waste && !IsStockMove(m)))
                return true;
        }
        return false;
    }
}
