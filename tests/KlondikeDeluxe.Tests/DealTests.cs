using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class DealTests
{
    [Fact]
    public void Shuffle_IsAPermutationOfTheDeck()
    {
        var shuffled = Deck.Shuffled(123);
        Assert.Equal(Deck.Size, shuffled.Length);
        Assert.Equal(Deck.Ordered().OrderBy(c => c.ToString()), shuffled.OrderBy(c => c.ToString()));
        Assert.NotEqual(Deck.Ordered(), shuffled);
    }

    [Fact]
    public void Deal_ColumnsHoldOneToSevenCards_OnlyTopFaceUp()
    {
        var game = GameState.Deal(1);
        for (int col = 0; col < GameState.TableauColumns; col++)
        {
            var column = game.Tableau[col];
            Assert.Equal(col + 1, column.Count);
            Assert.True(column[^1].FaceUp, $"column {col + 1} top card should be face up");
            Assert.All(column.Take(col), c => Assert.False(c.FaceUp));
        }
    }

    [Fact]
    public void Deal_RestGoesToStock_WasteAndFoundationsEmpty()
    {
        var game = GameState.Deal(1);
        Assert.Equal(24, game.Stock.Count);
        Assert.Empty(game.Waste);
        Assert.Equal(GameState.FoundationCount, game.Foundations.Length);
        Assert.All(game.Foundations, Assert.Empty);
    }

    [Fact]
    public void Deal_UsesEveryCardExactlyOnce()
    {
        var cards = GameState.Deal(99).AllCards().ToList();
        Assert.Equal(Deck.Size, cards.Count);
        Assert.Equal(Deck.Size, cards.Distinct().Count());
    }

    [Fact]
    public void SameSeed_GivesSameDeal() =>
        Assert.Equal(GameState.Deal(2024).Describe(), GameState.Deal(2024).Describe());

    /// <summary>
    /// Pins game #1 so recorded videos keep the same deal. If this fails, the shuffle
    /// or deal order changed and every saved seed now deals something different.
    /// </summary>
    [Fact]
    public void Seed1_DealIsStable()
    {
        var faceUp = GameState.Deal(1).Tableau.Select(c => c[^1].Card.ToString());
        Assert.Equal(["7♦", "6♦", "2♦", "2♣", "K♥", "J♠", "8♠"], faceUp);
    }

    [Fact]
    public void DifferentSeeds_GiveDifferentDeals()
    {
        var deals = Enumerable.Range(0, 200).Select(s => GameState.Deal(s).Describe()).ToList();
        Assert.Equal(deals.Count, deals.Distinct().Count());
    }
}
