namespace Klondike.Core;

public enum Suit { Clubs, Diamonds, Hearts, Spades }

public enum Rank { Ace = 1, Two, Three, Four, Five, Six, Seven, Eight, Nine, Ten, Jack, Queen, King }

/// <summary>A playing card. Immutable value.</summary>
public readonly record struct Card(Rank Rank, Suit Suit)
{
    public bool IsRed => Suit is Suit.Diamonds or Suit.Hearts;

    /// <summary>Corner index text: A, 2..10, J, Q, K.</summary>
    public string RankLabel => Rank switch
    {
        Rank.Ace => "A",
        Rank.Jack => "J",
        Rank.Queen => "Q",
        Rank.King => "K",
        _ => ((int)Rank).ToString(),
    };

    public override string ToString() => RankLabel + Suit switch
    {
        Suit.Clubs => "♣",
        Suit.Diamonds => "♦",
        Suit.Hearts => "♥",
        _ => "♠",
    };

    /// <summary>Reads the <see cref="ToString"/> form back, e.g. "7♦", "10♠", "K♥".</summary>
    public static Card Parse(string text)
    {
        if (text.Length < 2) throw new FormatException($"Not a card: '{text}'");
        var suit = text[^1] switch
        {
            '♣' => Suit.Clubs,
            '♦' => Suit.Diamonds,
            '♥' => Suit.Hearts,
            '♠' => Suit.Spades,
            _ => throw new FormatException($"Unknown suit in '{text}'"),
        };
        var rank = text[..^1] switch
        {
            "A" => Rank.Ace,
            "J" => Rank.Jack,
            "Q" => Rank.Queen,
            "K" => Rank.King,
            var n when int.TryParse(n, out int v) && v is >= 2 and <= 10 => (Rank)v,
            _ => throw new FormatException($"Unknown rank in '{text}'"),
        };
        return new Card(rank, suit);
    }
}
