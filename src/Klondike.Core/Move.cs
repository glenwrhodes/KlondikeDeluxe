namespace Klondike.Core;

public enum PileKind { Stock, Waste, Foundation, Tableau }

/// <summary>One pile on the table: its kind and, for foundations and tableau columns, which one (0-based).</summary>
public readonly record struct Pile(PileKind Kind, int Index = 0)
{
    public static Pile Tableau(int column) => new(PileKind.Tableau, column);

    public override string ToString() => Kind is PileKind.Tableau or PileKind.Foundation ? $"{Kind} {Index + 1}" : Kind.ToString();
}

/// <summary>Moving the top card of one pile onto another.</summary>
public readonly record struct Move(Pile From, Pile To)
{
    public static Move Tableau(int fromColumn, int toColumn) => new(Pile.Tableau(fromColumn), Pile.Tableau(toColumn));

    public override string ToString() => $"{From} -> {To}";
}
