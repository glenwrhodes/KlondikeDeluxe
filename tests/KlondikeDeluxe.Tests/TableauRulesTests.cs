using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class TableauRulesTests
{
    [Theory]
    [InlineData("7♦", "8♠", true)]    // red 7 on black 8
    [InlineData("7♣", "8♥", true)]    // black 7 on red 8
    [InlineData("7♣", "8♠", false)]   // same colour
    [InlineData("7♦", "8♥", false)]   // same colour
    [InlineData("6♦", "8♠", false)]   // two ranks lower
    [InlineData("9♦", "8♠", false)]   // higher
    [InlineData("K♥", "A♠", false)]   // no wrap-around
    public void Stacking_IsOneLowerOppositeColour(string card, string onto, bool allowed) =>
        Assert.Equal(allowed, Rules.CanStack(Card.Parse(card), Card.Parse(onto)));

    [Fact]
    public void LegalMove_PutsCardOnTarget()
    {
        var after = Rules.Apply(Board.Tableau("7♦", "8♠"), Move.Tableau(0, 1));
        Assert.Equal("", Board.Show(after, 0));
        Assert.Equal("8♠ 7♦", Board.Show(after, 1));
    }

    [Fact]
    public void IllegalMove_IsRejected_AndThrowsIfApplied()
    {
        var state = Board.Tableau("7♣", "8♠");
        Assert.False(Rules.IsLegal(state, Move.Tableau(0, 1)));
        Assert.Throws<InvalidOperationException>(() => Rules.Apply(state, Move.Tableau(0, 1)));
    }

    [Fact]
    public void OnlyAKing_MayFillAnEmptyColumn()
    {
        var state = Board.Tableau("K♠", "Q♥", "");
        Assert.True(Rules.IsLegal(state, Move.Tableau(0, 2)));
        Assert.False(Rules.IsLegal(state, Move.Tableau(1, 2)));
    }

    [Fact]
    public void UncoveredFaceDownCard_IsTurnedOver()
    {
        var state = Board.Tableau("[3♥] [K♣] 7♦", "8♠");
        Assert.True(Rules.Uncovers(state, Move.Tableau(0, 1)));
        var after = Rules.Apply(state, Move.Tableau(0, 1));
        Assert.Equal("[3♥] K♣", Board.Show(after, 0));
    }

    [Fact]
    public void FaceUpCardLeftBehind_StaysAsItIs()
    {
        var state = Board.Tableau("[3♥] 8♣ 7♦", "8♠");
        Assert.False(Rules.Uncovers(state, Move.Tableau(0, 1)));
        Assert.Equal("[3♥] 8♣", Board.Show(Rules.Apply(state, Move.Tableau(0, 1)), 0));
    }

    [Fact]
    public void CannotMoveOntoItself_FromEmpty_OrOntoFaceDown()
    {
        var state = Board.Tableau("7♦", "", "[8♠]");
        Assert.False(Rules.IsLegal(state, Move.Tableau(0, 0)));
        Assert.False(Rules.IsLegal(state, Move.Tableau(1, 0)));
        Assert.False(Rules.IsLegal(state, Move.Tableau(0, 2)));
    }

    [Fact]
    public void Apply_LeavesTheOriginalPositionUntouched()
    {
        var state = Board.Tableau("[3♥] 7♦", "8♠");
        Rules.Apply(state, Move.Tableau(0, 1));
        Assert.Equal("[3♥] 7♦", Board.Show(state, 0));
        Assert.Equal("8♠", Board.Show(state, 1));
    }

    [Fact]
    public void LegalMoves_ListsEveryTableauMove()
    {
        // Columns 5-7 are empty, so the king may go to any of them.
        var state = Board.Tableau("7♦", "8♠", "8♣", "K♥");
        Assert.Equal(
            [Move.Tableau(0, 1), Move.Tableau(0, 2), Move.Tableau(3, 4), Move.Tableau(3, 5), Move.Tableau(3, 6)],
            Rules.LegalMoves(state));
    }

    [Fact]
    public void Moves_KeepAll52CardsInPlay()
    {
        var state = GameState.Deal(7);
        foreach (var move in Rules.LegalMoves(state))
            Assert.Equal(Deck.Size, Rules.Apply(state, move).AllCards().Distinct().Count());
    }

    [Theory]
    [InlineData("A♠")]
    [InlineData("10♥")]
    [InlineData("Q♦")]
    public void Card_ParseReadsBackToString(string text) =>
        Assert.Equal(text, Card.Parse(text).ToString());
}
