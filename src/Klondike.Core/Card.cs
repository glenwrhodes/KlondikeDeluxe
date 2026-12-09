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
}
