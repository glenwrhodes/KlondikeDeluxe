using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class HintTests
{
    [Fact]
    public void FollowingTheHints_WinsGame18()
    {
        var state = GameState.Deal(18);
        for (int moves = 0; moves < 300 && !Rules.IsWon(state); moves++)
            state = Rules.Apply(state, Hint.Find(state) ?? throw new Xunit.Sdk.XunitException($"no hint after {moves} moves"));

        Assert.True(Rules.IsWon(state));
    }

    [Fact]
    public void NoHint_WhenNothingHelpsOrTheGameIsWon()
    {
        Assert.Null(Hint.Find(Positions.Stuck));
        Assert.Null(Hint.Find(Positions.Won));
    }

    [Fact]
    public void WithoutAWinningLine_DrawsOnlyIfTheStockHasAPlay()
    {
        // The only useful thing is to dig through the stock for the 4♣ that goes on 5♥.
        var digging = Positions.Stuck.With(stock: "4♣ J♥ 3♦");

        Assert.Equal(Move.Draw, Hint.Find(digging, budget: 1));
        Assert.Null(Hint.Find(Positions.Stuck, budget: 1));
    }

    [Theory]
    [InlineData(1), InlineData(2), InlineData(3), InlineData(4), InlineData(5), InlineData(7), InlineData(11), InlineData(13)]
    public void FollowingTheHints_EveryHintIsLegalAndNoPositionComesRoundAgain(int seed)
    {
        // A small search budget, so most hints come from the simpler rules when the search gives up.
        var state = GameState.Deal(seed);
        var seen = new HashSet<string> { state.Describe() };
        for (int moves = 0; moves < 400; moves++)
        {
            if (Hint.Find(state, budget: 200) is not { } hint) return;   // no moves left: fine
            Assert.True(Rules.IsLegal(state, hint), $"illegal hint {hint} in{Environment.NewLine}{state.Describe()}");
            state = Rules.Apply(state, hint);
            if (Rules.IsWon(state)) return;
            Assert.True(seen.Add(state.Describe()), $"hint {hint} came back to an earlier position{Environment.NewLine}{state.Describe()}");
        }
        Assert.Fail("hints went on for 400 moves without winning or running out");
    }
}
