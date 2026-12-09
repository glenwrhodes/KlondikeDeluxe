namespace Klondike.Core;

/// <summary>
/// What may be moved where, and what a move does. So far: a card, or a run of
/// face-up cards, from one tableau column onto another.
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

    public static bool IsLegal(GameState state, Move move)
    {
        if (move.From.Kind != PileKind.Tableau || move.To.Kind != PileKind.Tableau) return false;
        if (!IsColumn(move.From.Index) || !IsColumn(move.To.Index) || move.From == move.To) return false;

        var from = state.Tableau[move.From.Index];
        // The bottom card of the run is the one that has to fit.
        return IsMovableRun(from, move.Count) && CanPlaceOnTableau(from[^move.Count].Card, state.Tableau[move.To.Index]);
    }

    /// <summary>
    /// The position after <paramref name="move"/>. A face-down card left on top of the
    /// source column is turned face up. Throws if the move is not legal.
    /// </summary>
    public static GameState Apply(GameState state, Move move)
    {
        if (!IsLegal(state, move))
            throw new InvalidOperationException($"Illegal move {move}");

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

    /// <summary>Every legal move in this position, single cards and runs.</summary>
    public static IEnumerable<Move> LegalMoves(GameState state)
    {
        for (int from = 0; from < GameState.TableauColumns; from++)
            for (int count = 1; IsMovableRun(state.Tableau[from], count); count++)
                for (int to = 0; to < GameState.TableauColumns; to++)
                    if (IsLegal(state, Move.Tableau(from, to, count)))
                        yield return Move.Tableau(from, to, count);
    }

    private static bool IsColumn(int i) => i is >= 0 and < GameState.TableauColumns;
}
