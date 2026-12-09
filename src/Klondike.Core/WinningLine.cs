using System.Text;

namespace Klondike.Core;

/// <summary>
/// Finds a sequence of moves that wins a deal, for hints and the "game" frames script. A
/// depth-first search over <see cref="UsefulMoves"/> that never visits the same position twice.
/// It gives up after <c>budget</c> positions, so a deal it can't win quickly returns null.
/// </summary>
public static class WinningLine
{
    /// <summary>Most deals it can win take a few thousand positions at most; this gives up on the rest in about a second.</summary>
    public const int DefaultBudget = 30_000;

    private static readonly Dictionary<string, IReadOnlyList<Move>?> Cache = new();

    /// <summary>A winning line from <paramref name="start"/>, or null if none was found within the budget.</summary>
    public static IReadOnlyList<Move>? Find(GameState start, int budget = DefaultBudget)
    {
        string cacheKey = $"{budget}:{start.Describe()}";
        lock (Cache)
            if (Cache.TryGetValue(cacheKey, out var known))
                return known;

        var line = Search(start, budget);
        lock (Cache)
            Cache[cacheKey] = line;
        return line;
    }

    private static IReadOnlyList<Move>? Search(GameState start, int budget)
    {
        if (Rules.IsWon(start)) return [];

        var seen = new HashSet<string> { Key(start) };
        var path = new List<Move>();   // the moves leading to each position on the stack but the first
        var stack = new Stack<(GameState State, IEnumerator<Move> Moves)>();
        stack.Push((start, UsefulMoves(start).GetEnumerator()));

        while (stack.Count > 0)
        {
            var (state, moves) = stack.Peek();
            if (!moves.MoveNext())
            {
                stack.Pop();
                if (stack.Count > 0) path.RemoveAt(path.Count - 1);
                continue;
            }

            var move = moves.Current;
            var next = Rules.Apply(state, move);
            if (Rules.IsWon(next))
            {
                path.Add(move);
                return path;
            }
            if (!seen.Add(Key(next))) continue;
            if (seen.Count > budget) return null;

            path.Add(move);
            stack.Push((next, UsefulMoves(next).GetEnumerator()));
        }
        return null;
    }

    /// <summary>
    /// The legal moves worth making in this position, most promising first. Moves that only
    /// shuffle cards about are left out:
    /// <list type="bullet">
    /// <item>a card that can safely go up (an ace or two, or one whose lower opposite-colour cards
    ///   are already up, so nothing will ever need to sit on it) goes up without anything else offered;</item>
    /// <item>moves between columns are only offered if they turn a card over, empty a column for a
    ///   king, or let the card they expose go up;</item>
    /// <item>foundation cards are never taken back down, and of several empty columns or
    ///   foundations only the first is offered.</item>
    /// </list>
    /// Drawing from the stock (or turning the waste back over) comes last.
    /// </summary>
    public static IReadOnlyList<Move> UsefulMoves(GameState state)
    {
        var legal = Rules.LegalMoves(state).ToList();

        // Up to the foundations: one move per card (an ace fits every empty foundation).
        var ups = legal.Where(m => m.To.Kind == PileKind.Foundation).DistinctBy(m => m.From).ToList();
        foreach (var up in ups)
            if (IsSafeToPlayUp(state, TopCard(state, up.From)))
                return [up];

        int firstEmpty = Enumerable.Range(0, GameState.TableauColumns).FirstOrDefault(c => state.Tableau[c].IsEmpty, -1);
        bool OnUsefulColumn(Move m) => !state.Tableau[m.To.Index].IsEmpty || m.To.Index == firstEmpty;

        var uncovering = new List<Move>();
        var emptying = new List<Move>();
        var exposing = new List<Move>();
        foreach (var m in legal.Where(m => m.From.Kind == PileKind.Tableau && m.To.Kind == PileKind.Tableau && OnUsefulColumn(m)))
        {
            var column = state.Tableau[m.From.Index];
            if (m.Count == column.Count)
            {
                // Moving a whole column only helps if it frees the column for a king that isn't already at its foot.
                if (column[0].Card.Rank != Rank.King) emptying.Add(m);
            }
            else if (!column[^(m.Count + 1)].FaceUp)
                uncovering.Add(m);
            else if (Rules.FoundationFor(state, column[^(m.Count + 1)].Card) is not null)
                exposing.Add(m);
        }
        // Dig into the columns with the most face-down cards first.
        uncovering.Sort((a, b) => FaceDown(state, b.From.Index).CompareTo(FaceDown(state, a.From.Index)));

        var fromWaste = legal.Where(m => m.From.Kind == PileKind.Waste && m.To.Kind == PileKind.Tableau && OnUsefulColumn(m));
        var stock = legal.Where(m => m.From.Kind == PileKind.Stock || m.To.Kind == PileKind.Stock);

        return [.. ups, .. uncovering, .. fromWaste, .. emptying, .. exposing, .. stock];
    }

    /// <summary>
    /// True if nothing could ever want to be placed on this card in the tableau: it is an ace
    /// or a two, or both opposite-colour cards one rank lower are already on the foundations.
    /// </summary>
    private static bool IsSafeToPlayUp(GameState state, Card card)
    {
        if (card.Rank <= Rank.Two) return true;
        int needed = (int)card.Rank - 1;
        return Enum.GetValues<Suit>()
            .Where(s => new Card(Rank.Ace, s).IsRed != card.IsRed)
            .All(s => UpCount(state, s) >= needed);
    }

    private static int UpCount(GameState state, Suit suit) =>
        state.Foundations.FirstOrDefault(f => !f.IsEmpty && f[0].Suit == suit)?.Count ?? 0;

    private static int FaceDown(GameState state, int column) => state.Tableau[column].Count(t => !t.FaceUp);

    private static Card TopCard(GameState state, Pile pile) => pile.Kind == PileKind.Waste
        ? state.Waste[^1]
        : state.Tableau[pile.Index][^1].Card;

    /// <summary>
    /// A compact description of a position for the visited set. Foundations are told apart
    /// by suit, not by slot, and columns are sorted, so positions that differ only in which
    /// empty slot a pile went to count as the same.
    /// </summary>
    internal static string Key(GameState state)
    {
        static char C(Card c) => (char)('A' + (int)c.Suit * 13 + (int)c.Rank - 1);

        var sb = new StringBuilder(128);
        foreach (var suit in Enum.GetValues<Suit>())
            sb.Append((char)('a' + UpCount(state, suit)));
        sb.Append('|');

        var columns = state.Tableau.Select(col =>
        {
            var c = new StringBuilder(col.Count + 1);
            c.Append((char)('0' + col.Count(t => !t.FaceUp)));
            foreach (var t in col) c.Append(C(t.Card));
            return c.ToString();
        }).OrderBy(s => s, StringComparer.Ordinal);
        sb.AppendJoin('/', columns);

        sb.Append('|');
        foreach (var c in state.Stock) sb.Append(C(c));
        sb.Append('|');
        foreach (var c in state.Waste) sb.Append(C(c));
        return sb.ToString();
    }
}
