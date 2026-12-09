namespace Klondike.Core;

/// <summary>
/// What may be moved where, and what a move does. So far: a card, or a run of
/// face-up cards, from one tableau column onto another; drawing from the stock and
/// turning the waste back over; and playing the waste card onto the tableau.
/// </summary>
public static class Rules
{
    /// <summary>Tableau stacking: one rank lower and the opposite colour (a red 7 on a black 8).</summary>
    public static bool CanStack(Card card, Card onto) =>
        card.IsRed != onto.IsRed && onto.Rank == card.Rank + 1;

    /// <summary>Can <paramref name="card"/> go on top of this tableau column? Only a king may fill an empty column.</summary>
    public static bool CanPlaceOnTableau(Card card, IReadOnlyList<TableauCard> column) =>
        column.Count == 0
            ? card.Rank == Rank.King
            : column[^1].FaceUp && CanStack(card, column[^1].Card);

    /// <summary>
    /// Can the top <paramref name="count"/> cards of this column be picked up together?
    /// They must all be face up and already built down in alternating colours.
    /// </summary>
    public static bool IsMovableRun(IReadOnlyList<TableauCard> column, int count)
    {
        if (count < 1 || count > column.Count) return false;
        for (int i = column.Count - count; i < column.Count; i++)
        {
            if (!column[i].FaceUp) return false;
            if (i > column.Count - count && !CanStack(column[i].Card, column[i - 1].Card)) return false;
        }
        return true;
    }

    public static bool IsLegal(GameState state, Move move) => (move.From.Kind, move.To.Kind) switch
    {
        // Draw one: the stock's top card turns face up onto the waste.
        (PileKind.Stock, PileKind.Waste) => move.Count == 1 && !state.Stock.IsEmpty,

        // Only once the stock is empty, the whole waste turns back over into it.
        (PileKind.Waste, PileKind.Stock) => state.Stock.IsEmpty && !state.Waste.IsEmpty && move.Count == state.Waste.Count,

        // The top waste card plays onto the tableau under the usual rules.
        (PileKind.Waste, PileKind.Tableau) =>
            move.Count == 1 && IsColumn(move.To.Index) && !state.Waste.IsEmpty
            && CanPlaceOnTableau(state.Waste[^1], state.Tableau[move.To.Index]),

        // The bottom card of the run is the one that has to fit.
        (PileKind.Tableau, PileKind.Tableau) =>
            IsColumn(move.From.Index) && IsColumn(move.To.Index) && move.From != move.To
            && IsMovableRun(state.Tableau[move.From.Index], move.Count)
            && CanPlaceOnTableau(state.Tableau[move.From.Index][^move.Count].Card, state.Tableau[move.To.Index]),

        _ => false,
    };

    /// <summary>
    /// The position after <paramref name="move"/>. A face-down card left on top of the
    /// source column is turned face up. Throws if the move is not legal.
    /// </summary>
    public static GameState Apply(GameState state, Move move)
    {
        if (!IsLegal(state, move))
            throw new InvalidOperationException($"Illegal move {move}");

        switch (move.From.Kind, move.To.Kind)
        {
            case (PileKind.Stock, PileKind.Waste):
                return state with { Stock = state.Stock.RemoveAt(state.Stock.Count - 1), Waste = state.Waste.Add(state.Stock[^1]) };

            case (PileKind.Waste, PileKind.Stock):
                // Turning the pile over puts the first card drawn back on top, so the stock deals in the same order again.
                return state with { Stock = state.Waste.Reverse(), Waste = [] };

            case (PileKind.Waste, PileKind.Tableau):
                return state with
                {
                    Waste = state.Waste.RemoveAt(state.Waste.Count - 1),
                    Tableau = state.Tableau.SetItem(move.To.Index, state.Tableau[move.To.Index].Add(new TableauCard(state.Waste[^1], FaceUp: true))),
                };
        }

        var from = state.Tableau[move.From.Index];
        int keep = from.Count - move.Count;
        var moving = from.GetRange(keep, move.Count);
        var remaining = from.GetRange(0, keep);
        if (remaining.Count > 0 && !remaining[^1].FaceUp)
            remaining = remaining.SetItem(remaining.Count - 1, remaining[^1] with { FaceUp = true });

        var tableau = state.Tableau
            .SetItem(move.From.Index, remaining)
            .SetItem(move.To.Index, state.Tableau[move.To.Index].AddRange(moving));
        return state with { Tableau = tableau };
    }

    /// <summary>True if <paramref name="move"/> would turn over a face-down card.</summary>
    public static bool Uncovers(GameState state, Move move)
    {
        if (move.From.Kind != PileKind.Tableau) return false;
        var from = state.Tableau[move.From.Index];
        return from.Count > move.Count && !from[^(move.Count + 1)].FaceUp;
    }

    /// <summary>
    /// Every legal move in this position: tableau cards and runs, then the waste card onto
    /// the tableau, then drawing from the stock (or turning the waste back over).
    /// </summary>
    public static IEnumerable<Move> LegalMoves(GameState state)
    {
        for (int from = 0; from < GameState.TableauColumns; from++)
            for (int count = 1; IsMovableRun(state.Tableau[from], count); count++)
                for (int to = 0; to < GameState.TableauColumns; to++)
                    if (IsLegal(state, Move.Tableau(from, to, count)))
                        yield return Move.Tableau(from, to, count);

        for (int to = 0; to < GameState.TableauColumns; to++)
            if (IsLegal(state, Move.WasteToTableau(to)))
                yield return Move.WasteToTableau(to);

        if (IsLegal(state, Move.Draw))
            yield return Move.Draw;
        else if (IsLegal(state, Move.Recycle(state.Waste.Count)))
            yield return Move.Recycle(state.Waste.Count);
    }

    private static bool IsColumn(int i) => i is >= 0 and < GameState.TableauColumns;
}
