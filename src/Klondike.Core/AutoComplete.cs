namespace Klondike.Core;

/// <summary>
/// Finishing a game that can no longer be lost. Once every tableau card is face up, each column
/// is a run built down from its foot, so its top card is its lowest. The lowest card not yet on
/// the foundations is then always on top of a column or somewhere in the stock or waste, where
/// going round the stock brings it up, and it always fits its foundation. So playing the lowest
/// card that goes up, and drawing when none does, always wins.
/// </summary>
public static class AutoComplete
{
    /// <summary>True when there are cards still to go up and every tableau card is face up.</summary>
    public static bool CanFinish(GameState state) =>
        !AllUp(state) && state.Tableau.All(column => column.All(t => t.FaceUp));

    /// <summary>Nothing left in the stock, the waste or the tableau (in a whole deck: the game is won).</summary>
    private static bool AllUp(GameState state) =>
        state.Stock.IsEmpty && state.Waste.IsEmpty && state.Tableau.All(column => column.IsEmpty);

    /// <summary>
    /// The moves that finish the game from here: the lowest card that can go up goes up
    /// (the leftmost, of two the same rank), otherwise a card is drawn (or the waste turned
    /// back over). Empty if the game can't be finished this way yet.
    /// </summary>
    public static IReadOnlyList<Move> Moves(GameState state)
    {
        if (!CanFinish(state)) return [];

        var moves = new List<Move>();
        while (!AllUp(state))
        {
            var move = LowestUp(state)
                ?? (Rules.IsLegal(state, Move.Draw) ? Move.Draw : Move.Recycle(state.Waste.Count));
            moves.Add(move);
            state = Rules.Apply(state, move);

            // Each card goes up within two trips round the stock, so this only guards against a bug.
            if (moves.Count > 52 * 60) throw new InvalidOperationException("auto-complete went round and round");
        }
        return moves;
    }

    private static Move? LowestUp(GameState state)
    {
        Move? best = null;
        Rank bestRank = Rank.King + 1;
        Pile[] sources = [.. Enumerable.Range(0, GameState.TableauColumns).Select(Pile.Tableau), Pile.Waste];
        foreach (var from in sources)
        {
            Card? top = from.Kind == PileKind.Waste
                ? (state.Waste.IsEmpty ? null : state.Waste[^1])
                : (state.Tableau[from.Index].IsEmpty ? null : state.Tableau[from.Index][^1].Card);
            if (top is not { } card || card.Rank >= bestRank) continue;
            if (Rules.FoundationFor(state, card) is int f)
            {
                best = new Move(from, Pile.Foundation(f));
                bestRank = card.Rank;
            }
        }
        return best;
    }
}
