using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class CardTests
{
    [Theory]
    [InlineData(Suit.Hearts, true)]
    [InlineData(Suit.Diamonds, true)]
    [InlineData(Suit.Spades, false)]
    [InlineData(Suit.Clubs, false)]
    public void IsRed_ByColourOfSuit(Suit suit, bool red) =>
        Assert.Equal(red, new Card(Rank.Five, suit).IsRed);

    [Theory]
    [InlineData(Rank.Ace, "A")]
    [InlineData(Rank.Ten, "10")]
    [InlineData(Rank.Queen, "Q")]
    public void RankLabel_MatchesCornerIndex(Rank rank, string label) =>
        Assert.Equal(label, new Card(rank, Suit.Clubs).RankLabel);

    [Fact]
    public void ToString_IsRankThenSuitSymbol() =>
        Assert.Equal("A♠", new Card(Rank.Ace, Suit.Spades).ToString());
}
