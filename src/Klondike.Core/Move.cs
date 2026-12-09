namespace Klondike.Core;

public enum PileKind { Stock, Waste, Foundation, Tableau }

/// <summary>One pile on the table: its kind and, for foundations and tableau columns, which one (0-based).</summary>
public readonly record struct Pile(PileKind Kind, int Index = 0)
{
    public static Pile Stock => new(PileKind.Stock);
    public static Pile Waste => new(PileKind.Waste);
    public static Pile Tableau(int column) => new(PileKind.Tableau, column);
    public static Pile Foundation(int index) => new(PileKind.Foundation, index);

    public override string ToString() => Kind is PileKind.Tableau or PileKind.Foundation ? $"{Kind} {Index + 1}" : Kind.ToString();
}

/// <summary>
/// Moving the top <see cref="Count"/> cards of one pile onto another.
/// Count is 1 for a single card; more for a run of face-up cards in the tableau, or for
/// the whole waste turned back over into the stock.
/// </summary>
public readonly record struct Move(Pile From, Pile To, int Count = 1)
{
    public static Move Tableau(int fromColumn, int toColumn, int count = 1) =>
        new(Pile.Tableau(fromColumn), Pile.Tableau(toColumn), count);

    /// <summary>Turn the top card of the stock face up onto the waste.</summary>
    public static Move Draw => new(Pile.Stock, Pile.Waste);

    /// <summary>Turn the whole waste (<paramref name="cards"/> cards) back over into the empty stock.</summary>
    public static Move Recycle(int cards) => new(Pile.Waste, Pile.Stock, cards);

    /// <summary>Play the top waste card onto a tableau column.</summary>
    public static Move WasteToTableau(int column) => new(Pile.Waste, Pile.Tableau(column));

    public override string ToString() => Count == 1 ? $"{From} -> {To}" : $"{Count} cards {From} -> {To}";
}
