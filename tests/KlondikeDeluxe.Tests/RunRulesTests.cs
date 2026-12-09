using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class RunRulesTests
{
    [Fact]
    public void Run_MovesTogether_InOrder()
    {
        var state = Board.Tableau("[2♣] 9♠ 8♥ 7♣", "10♦");
        var after = Rules.Apply(state, Move.Tableau(0, 1, count: 3));
        Assert.Equal("2♣", Board.Show(after, 0));                // uncovered and turned over
        Assert.Equal("10♦ 9♠ 8♥ 7♣", Board.Show(after, 1));
    }

    [Fact]
    public void BottomCardOfTheRun_IsTheOneThatMustFit()
    {
        var state = Board.Tableau("9♠ 8♥ 7♣", "10♠", "8♣");
        Assert.False(Rules.IsLegal(state, Move.Tableau(0, 1, 3)));  // 9♠ on 10♠: same colour
        Assert.False(Rules.IsLegal(state, Move.Tableau(0, 2, 1)));  // 7♣ on 8♣: same colour
        Assert.False(Rules.IsLegal(state, Move.Tableau(0, 1, 2)));  // 8♥ on 10♠: wrong rank
    }

    [Fact]
    public void PartOfARun_CanMove()
    {
        var state = Board.Tableau("9♠ 8♥ 7♣", "9♣");
        Assert.True(Rules.IsLegal(state, Move.Tableau(0, 1, 2)));    // 8♥ 7♣ onto 9♣
        Assert.Equal("9♠", Board.Show(Rules.Apply(state, Move.Tableau(0, 1, 2)), 0));
    }

    [Fact]
    public void Run_MayNotIncludeFaceDownCards()
    {
        var state = Board.Tableau("[9♠] 8♥ 7♣", "10♦");
        Assert.False(Rules.IsMovableRun(state.Tableau[0], 3));
        Assert.False(Rules.IsLegal(state, Move.Tableau(0, 1, 3)));
    }

    [Fact]
    public void Run_MustAlreadyBeBuiltDown()
    {
        var state = Board.Tableau("9♠ 3♥", "10♦");
        Assert.False(Rules.IsMovableRun(state.Tableau[0], 2));
        Assert.False(Rules.IsLegal(state, Move.Tableau(0, 1, 2)));
    }

    [Fact]
    public void KingRun_MayFillAnEmptyColumn()
    {
        var state = Board.Tableau("[4♦] K♠ Q♥");
        Assert.True(Rules.IsLegal(state, Move.Tableau(0, 1, 2)));
        Assert.False(Rules.IsLegal(state, Move.Tableau(0, 1, 1)));   // the queen alone may not
        Assert.True(Rules.Uncovers(state, Move.Tableau(0, 1, 2)));
    }

    [Fact]
    public void Uncovers_LooksBelowTheWholeRun()
    {
        var state = Board.Tableau("[2♣] 9♠ 8♥", "9♣", "10♦");
        Assert.False(Rules.Uncovers(state, Move.Tableau(0, 1, 1)));  // 9♠ is still on top of 2♣
        Assert.True(Rules.Uncovers(state, Move.Tableau(0, 2, 2)));
    }

    [Fact]
    public void LegalMoves_IncludesRuns()
    {
        var state = Board.Tableau("9♠ 8♥", "10♦", "9♣");
        Assert.Contains(Move.Tableau(0, 1, 2), Rules.LegalMoves(state));
        Assert.Contains(Move.Tableau(0, 2, 1), Rules.LegalMoves(state));
    }
}
