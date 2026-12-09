using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class AutoCompleteTests
{
    [Fact]
    public void OnlyOnceEveryTableauCardIsFaceUp()
    {
        Assert.False(AutoComplete.CanFinish(GameState.Deal(1)));
        Assert.False(AutoComplete.CanFinish(Board.Tableau("[A♠] 2♥")));
        Assert.True(AutoComplete.CanFinish(Board.Tableau("A♠ ", "2♥").With(stock: "A♥")));
        Assert.False(AutoComplete.CanFinish(Positions.Won));
        Assert.Empty(AutoComplete.Moves(GameState.Deal(1)));
    }

    [Fact]
    public void DigsThroughTheStockForTheCardsItNeeds()
    {
        // Every ace and two is buried in the stock or waste, under the cards that need them.
        var state = Board.Tableau("K♠ Q♥ J♣ 10♦ 9♠ 8♥ 7♣ 6♦ 5♠ 4♥ 3♣", "K♥ Q♣ J♦ 10♠ 9♥ 8♣ 7♦ 6♠ 5♥ 4♣ 3♦",
                                  "K♣ Q♦ J♠ 10♥ 9♣ 8♦ 7♠ 6♥ 5♣ 4♦ 3♠", "K♦ Q♠ J♥ 10♣ 9♦ 8♠ 7♥ 6♣ 5♦ 4♠ 3♥")
            .With(stock: "2♣ A♥ 2♦ A♠", waste: "A♣ 2♠ A♦ 2♥");

        Assert.True(Rules.IsWon(Finish(state)));
    }

    [Theory]
    [InlineData(18), InlineData(6), InlineData(9)]
    public void FinishesEveryWinnableDealFromTheMomentAllItsCardsAreFaceUp(int seed)
    {
        var state = GameState.Deal(seed);
        var line = WinningLine.Find(state);
        Assert.NotNull(line);
        foreach (var move in line)
        {
            if (AutoComplete.CanFinish(state)) break;
            state = Rules.Apply(state, move);
        }

        Assert.True(Rules.IsWon(Finish(state)));
    }

    [Fact]
    public void SendsTheLowestCardUpFirst()
    {
        var state = Board.Tableau("3♠", "A♥", "2♠").WithFoundations("A♠");

        Assert.Equal(new Move(Pile.Tableau(1), Pile.Foundation(1)), AutoComplete.Moves(state)[0]);
    }

    /// <summary>Plays every auto-complete move (each must be legal) and returns where it ends.</summary>
    private static GameState Finish(GameState state)
    {
        foreach (var move in AutoComplete.Moves(state))
            state = Rules.Apply(state, move);
        return state;
    }
}
