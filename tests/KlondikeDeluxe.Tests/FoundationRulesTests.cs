using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class FoundationRulesTests
{
    private static Move Up(Pile from, int foundation) => new(from, Pile.Foundation(foundation));

    [Fact]
    public void OnlyAnAceStartsAFoundation()
    {
        var state = Board.Tableau("A♠", "2♠");

        Assert.True(Rules.IsLegal(state, Up(Pile.Tableau(0), 0)));
        Assert.False(Rules.IsLegal(state, Up(Pile.Tableau(1), 0)));
    }

    [Fact]
    public void FoundationsBuildUpBySuit()
    {
        var state = Board.Tableau("2♠", "2♣", "3♠").WithFoundations("A♠");

        Assert.True(Rules.IsLegal(state, Up(Pile.Tableau(0), 0)));    // 2♠ on A♠
        Assert.False(Rules.IsLegal(state, Up(Pile.Tableau(1), 0)));   // wrong suit
        Assert.False(Rules.IsLegal(state, Up(Pile.Tableau(2), 0)));   // skips the 2
    }

    [Fact]
    public void PlayingUpFromTheTableauTurnsOverTheCardBeneath()
    {
        var state = Board.Tableau("[9♦] A♥");
        var move = Up(Pile.Tableau(0), 2);

        Assert.True(Rules.Uncovers(state, move));
        var after = Rules.Apply(state, move);

        Assert.Equal("A♥", string.Join(" ", after.Foundations[2]));
        Assert.Equal("9♦", Board.Show(after, 0));
    }

    [Fact]
    public void TheWasteCardPlaysUp()
    {
        var state = Board.Tableau().With(waste: "5♦ 2♥").WithFoundations("", "A♥");

        var after = Rules.Apply(state, Up(Pile.Waste, 1));

        Assert.Equal("A♥ 2♥", string.Join(" ", after.Foundations[1]));
        Assert.Equal("5♦", string.Join(" ", after.Waste));
    }

    [Fact]
    public void RunsDoNotGoUpWhole_OnlyTheTopCard()
    {
        var state = Board.Tableau("3♥ 2♠").WithFoundations("A♠ 2♠ 3♠ 4♠ 5♠ 6♠ 7♠ 8♠ 9♠ 10♠ J♠ Q♠", "A♥ 2♥");

        Assert.False(Rules.IsLegal(state, new Move(Pile.Tableau(0), Pile.Foundation(1), Count: 2)));
    }

    [Fact]
    public void FaceDownCardsNeverGoUp()
    {
        Assert.False(Rules.IsLegal(Board.Tableau("[A♠]"), Up(Pile.Tableau(0), 0)));
    }

    [Fact]
    public void AFoundationCardCanComeBackDownOntoTheTableau()
    {
        var state = Board.Tableau("4♠").WithFoundations("A♥ 2♥ 3♥");
        var down = new Move(Pile.Foundation(0), Pile.Tableau(0));

        Assert.True(Rules.IsLegal(state, down));
        var after = Rules.Apply(state, down);
        Assert.Equal("4♠ 3♥", Board.Show(after, 0));
        Assert.Equal("A♥ 2♥", string.Join(" ", after.Foundations[0]));

        Assert.False(Rules.IsLegal(state, new Move(Pile.Foundation(0), Pile.Tableau(1))));   // 3♥ is no king
        Assert.False(Rules.IsLegal(state, new Move(Pile.Foundation(0), Pile.Foundation(1)))); // not sideways
    }

    [Fact]
    public void FoundationFor_FindsTheFoundationACardFits()
    {
        var state = Board.Tableau().WithFoundations("A♣", "A♦ 2♦");

        Assert.Equal(1, Rules.FoundationFor(state, Card.Parse("3♦")));
        Assert.Equal(0, Rules.FoundationFor(state, Card.Parse("2♣")));
        Assert.Equal(2, Rules.FoundationFor(state, Card.Parse("A♠")));   // first empty one
        Assert.Null(Rules.FoundationFor(state, Card.Parse("4♦")));
    }

    [Fact]
    public void IsWon_OnlyWhenAll52CardsAreUp()
    {
        string Suit(string s) => string.Join(" ", new[] { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K" }.Select(r => r + s));
        var won = Board.Tableau().WithFoundations(Suit("♠"), Suit("♥"), Suit("♦"), Suit("♣"));
        Assert.True(Rules.IsWon(won));

        var almost = Board.Tableau("K♣").WithFoundations(Suit("♠"), Suit("♥"), Suit("♦"), Suit("♣").Replace(" K♣", ""));
        Assert.False(Rules.IsWon(almost));
        Assert.True(Rules.IsWon(Rules.Apply(almost, Up(Pile.Tableau(0), 3))));
    }

    [Fact]
    public void LegalMoves_IncludePlaysUpAndBackDown()
    {
        var state = Board.Tableau("A♦", "3♣").With(waste: "2♠").WithFoundations("A♠", "A♥ 2♥");
        var moves = Rules.LegalMoves(state).ToList();

        Assert.Contains(Up(Pile.Tableau(0), 2), moves);
        Assert.Contains(Up(Pile.Waste, 0), moves);
        Assert.Contains(new Move(Pile.Foundation(1), Pile.Tableau(1)), moves);   // 2♥ down onto 3♣
    }
}
