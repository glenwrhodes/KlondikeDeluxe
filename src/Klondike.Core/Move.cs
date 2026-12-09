namespace Klondike.Core;

public enum PileKind { Stock, Waste, Foundation, Tableau }

/// <summary>One pile on the table: its kind and, for foundations and tableau columns, which one (0-based).</summary>
public readonly record struct Pile(PileKind Kind, int Index = 0)
{
    public static Pile Tableau(int column) => new(PileKind.Tableau, column);

    public override string ToString() => Kind is PileKind.Tableau or PileKind.Foundation ? $"{Kind} {Index + 1}" : Kind.ToString();
}

/// <summary>
/// Moving the top <see cref="Count"/> cards of one pile onto another, keeping their order.
/// Count is 1 for a single card; more for a run of face-up cards in the tableau.
/// </summary>
public readonly record struct Move(Pile From, Pile To, int Count = 1)
{
    public static Move Tableau(int fromColumn, int toColumn, int count = 1) =>
        new(Pile.Tableau(fromColumn), Pile.Tableau(toColumn), count);

    public override string ToString() => Count == 1 ? $"{From} -> {To}" : $"{Count} cards {From} -> {To}";
}
