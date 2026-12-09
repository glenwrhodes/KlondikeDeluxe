using System.Collections.Immutable;

namespace Klondike.Core;

/// <summary>
/// What may be moved where, and what a move does: cards and runs between tableau columns,
/// drawing from the stock and turning the waste back over, playing the waste card, building
/// the foundations up by suit from the ace, and taking a foundation card back down.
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

    /// <summary>Foundations build up by suit: an ace on an empty one, then 2, 3 ... king of the same suit.</summary>
    public static bool CanPlaceOnFoundation(Card card, IReadOnlyList<Card> foundation) =>
        foundation.Count == 0
            ? card.Rank == Rank.Ace
            : foundation[^1].Suit == card.Suit && card.Rank == foundation[^1].Rank + 1;

    /// <summary>The foundation <paramref name="card"/> can go on right now, if any.</summary>
    public static int? FoundationFor(GameState state, Card card)
    {
        for (int i = 0; i < GameState.FoundationCount; i++)
            if (CanPlaceOnFoundation(card, state.Foundations[i]))
                return i;
        return null;
    }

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
        if (!IsPile(move.From) || !IsPile(move.To) || move.From == move.To) return false;

        switch (move.From.Kind, move.To.Kind)
        {
            // Draw one: the stock's top card turns face up onto the waste.
            case (PileKind.Stock, PileKind.Waste):
                return move.Count == 1 && !state.Stock.IsEmpty;

            // Only once the stock is empty, the whole waste turns back over into it.
            case (PileKind.Waste, PileKind.Stock):
                return state.Stock.IsEmpty && !state.Waste.IsEmpty && move.Count == state.Waste.Count;
        }

        // Everything else moves face-up cards from the top of one pile onto a column or a foundation.
        if (move.From.Kind == PileKind.Stock || move.To.Kind is PileKind.Stock or PileKind.Waste) return false;
        if (move.From.Kind == PileKind.Foundation && move.To.Kind == PileKind.Foundation) return false;
        if (move.Count != 1 && !(move.From.Kind == PileKind.Tableau && move.To.Kind == PileKind.Tableau)) return false;

        Card? bottom = move.From.Kind switch
        {
            PileKind.Waste => state.Waste.IsEmpty ? null : state.Waste[^1],
            PileKind.Foundation => state.Foundations[move.From.Index] is { IsEmpty: false } f ? f[^1] : null,
            // The bottom card of the run is the one that has to fit.
            _ => IsMovableRun(state.Tableau[move.From.Index], move.Count) ? state.Tableau[move.From.Index][^move.Count].Card : null,
        };
        if (bottom is not { } card) return false;

        return move.To.Kind == PileKind.Tableau
            ? CanPlaceOnTableau(card, state.Tableau[move.To.Index])
            : CanPlaceOnFoundation(card, state.Foundations[move.To.Index]);
    }

    /// <summary>
    /// The position after <paramref name="move"/>. A face-down card left on top of the
    /// source column is turned face up. Throws if the move is not legal.
    /// </summary>
    public static GameState Apply(GameState state, Move move)
    {
        if (!IsLegal(state, move))
            throw new InvalidOperationException($"Illegal move {move}");

        // Turning the pile over puts the first card drawn back on top, so the stock deals in the same order again.
        if (move.From.Kind == PileKind.Waste && move.To.Kind == PileKind.Stock)
            return state with { Stock = state.Waste.Reverse(), Waste = [] };

        var (cards, rest) = Take(state, move.From, move.Count);
        return Put(rest, move.To, cards);
    }

    /// <summary>True if <paramref name="move"/> would turn over a face-down card.</summary>
    public static bool Uncovers(GameState state, Move move)
    {
        if (move.From.Kind != PileKind.Tableau) return false;
        var from = state.Tableau[move.From.Index];
        return from.Count > move.Count && !from[^(move.Count + 1)].FaceUp;
    }

    /// <summary>All 52 cards are on the foundations.</summary>
    public static bool IsWon(GameState state) => state.Foundations.Sum(f => f.Count) == Deck.Size;

    /// <summary>
    /// Every legal move in this position: cards up to the foundations, tableau cards and
    /// runs, the waste card onto the tableau, foundation cards back down, then drawing from
    /// the stock (or turning the waste back over).
    /// </summary>
    public static IEnumerable<Move> LegalMoves(GameState state)
    {
        Pile[] sources = [Pile.Waste, .. Enumerable.Range(0, GameState.TableauColumns).Select(Pile.Tableau)];
        foreach (var from in sources)
            for (int f = 0; f < GameState.FoundationCount; f++)
                if (IsLegal(state, new Move(from, Pile.Foundation(f))))
                    yield return new Move(from, Pile.Foundation(f));

        for (int from = 0; from < GameState.TableauColumns; from++)
            for (int count = 1; IsMovableRun(state.Tableau[from], count); count++)
                for (int to = 0; to < GameState.TableauColumns; to++)
                    if (IsLegal(state, Move.Tableau(from, to, count)))
                        yield return Move.Tableau(from, to, count);

        for (int to = 0; to < GameState.TableauColumns; to++)
            if (IsLegal(state, Move.WasteToTableau(to)))
                yield return Move.WasteToTableau(to);

        for (int f = 0; f < GameState.FoundationCount; f++)
            for (int to = 0; to < GameState.TableauColumns; to++)
                if (IsLegal(state, new Move(Pile.Foundation(f), Pile.Tableau(to))))
                    yield return new Move(Pile.Foundation(f), Pile.Tableau(to));

        if (IsLegal(state, Move.Draw))
            yield return Move.Draw;
        else if (IsLegal(state, Move.Recycle(state.Waste.Count)))
            yield return Move.Recycle(state.Waste.Count);
    }

    /// <summary>Lift the top <paramref name="count"/> cards off a pile, turning over a face-down card left on top of a column.</summary>
    private static (ImmutableList<Card> Cards, GameState Remaining) Take(GameState state, Pile pile, int count)
    {
        switch (pile.Kind)
        {
            case PileKind.Stock:
                return (state.Stock.GetRange(state.Stock.Count - count, count),
                        state with { Stock = state.Stock.RemoveRange(state.Stock.Count - count, count) });
            case PileKind.Waste:
                return (state.Waste.GetRange(state.Waste.Count - count, count),
                        state with { Waste = state.Waste.RemoveRange(state.Waste.Count - count, count) });
            case PileKind.Foundation:
            {
                var f = state.Foundations[pile.Index];
                return (f.GetRange(f.Count - count, count),
                        state with { Foundations = state.Foundations.SetItem(pile.Index, f.RemoveRange(f.Count - count, count)) });
            }
            default:
            {
                var column = state.Tableau[pile.Index];
                int keep = column.Count - count;
                var remaining = column.GetRange(0, keep);
                if (remaining.Count > 0 && !remaining[^1].FaceUp)
                    remaining = remaining.SetItem(remaining.Count - 1, remaining[^1] with { FaceUp = true });
                var cards = column.GetRange(keep, count).Select(t => t.Card).ToImmutableList();
                return (cards, state with { Tableau = state.Tableau.SetItem(pile.Index, remaining) });
            }
        }
    }

    /// <summary>Lay cards on top of a pile, face up.</summary>
    private static GameState Put(GameState state, Pile pile, ImmutableList<Card> cards) => pile.Kind switch
    {
        PileKind.Waste => state with { Waste = state.Waste.AddRange(cards) },
        PileKind.Foundation => state with { Foundations = state.Foundations.SetItem(pile.Index, state.Foundations[pile.Index].AddRange(cards)) },
        PileKind.Tableau => state with
        {
            Tableau = state.Tableau.SetItem(pile.Index, state.Tableau[pile.Index].AddRange(cards.Select(c => new TableauCard(c, FaceUp: true)))),
        },
        _ => throw new InvalidOperationException($"Cards are not put onto the {pile}"),
    };

    private static bool IsPile(Pile pile) => pile.Kind switch
    {
        PileKind.Tableau => pile.Index is >= 0 and < GameState.TableauColumns,
        PileKind.Foundation => pile.Index is >= 0 and < GameState.FoundationCount,
        _ => pile.Index == 0,
    };
}
