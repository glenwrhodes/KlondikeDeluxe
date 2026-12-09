using System.Collections.Immutable;

namespace Klondike.Core;

/// <summary>A card in a tableau column, which may be face down.</summary>
public readonly record struct TableauCard(Card Card, bool FaceUp)
{
    public override string ToString() => FaceUp ? Card.ToString() : $"[{Card}]";
}

/// <summary>
/// One position of a Klondike game. Immutable: moves will produce new states,
/// which is what makes unlimited undo simple later.
/// In every pile the last element is the top card.
/// </summary>
public sealed record GameState(
    int Seed,
    ImmutableList<Card> Stock,
    ImmutableList<Card> Waste,
    ImmutableArray<ImmutableList<Card>> Foundations,
    ImmutableArray<ImmutableList<TableauCard>> Tableau)
{
    public const int TableauColumns = 7;
    public const int FoundationCount = 4;

    /// <summary>
    /// Shuffle from <paramref name="seed"/> and deal the classic way: row by row,
    /// left to right, so column n gets n + 1 cards with only its top card face up.
    /// The 24 cards left over go to the stock, face down.
    /// </summary>
    public static GameState Deal(int seed)
    {
        var deck = Deck.Shuffled(seed);
        var columns = Enumerable.Range(0, TableauColumns).Select(_ => ImmutableList.CreateBuilder<TableauCard>()).ToArray();

        int next = 0;
        for (int row = 0; row < TableauColumns; row++)
            for (int col = row; col < TableauColumns; col++)
                columns[col].Add(new TableauCard(deck[next++], FaceUp: col == row));

        return new GameState(
            seed,
            Stock: deck[next..].ToImmutableList(),
            Waste: ImmutableList<Card>.Empty,
            Foundations: Enumerable.Repeat(ImmutableList<Card>.Empty, FoundationCount).ToImmutableArray(),
            Tableau: columns.Select(c => c.ToImmutable()).ToImmutableArray());
    }

    /// <summary>Every card in the game: stock, waste, foundations, then tableau columns.</summary>
    public IEnumerable<Card> AllCards() =>
        Stock.Concat(Waste)
            .Concat(Foundations.SelectMany(f => f))
            .Concat(Tableau.SelectMany(col => col.Select(t => t.Card)));

    /// <summary>One line per pile, bottom card first, for logs and test failure messages.</summary>
    public string Describe() => string.Join(Environment.NewLine,
        new[] { $"stock: {string.Join(" ", Stock)}", $"waste: {string.Join(" ", Waste)}" }
            .Concat(Foundations.Select((f, i) => $"foundation {i + 1}: {string.Join(" ", f)}"))
            .Concat(Tableau.Select((c, i) => $"column {i + 1}: {string.Join(" ", c)}")));
}
