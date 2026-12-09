namespace Klondike.Core;

public static class Deck
{
    public const int Size = 52;

    /// <summary>All 52 cards, suit by suit, Ace to King.</summary>
    public static Card[] Ordered() =>
        Enum.GetValues<Suit>().SelectMany(s => Enum.GetValues<Rank>().Select(r => new Card(r, s))).ToArray();

    /// <summary>The deck shuffled (Fisher-Yates) from <paramref name="seed"/>. Same seed, same order.</summary>
    public static Card[] Shuffled(int seed)
    {
        var cards = Ordered();
        var rng = new SeededRandom((ulong)seed);
        for (int i = cards.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
        return cards;
    }
}
