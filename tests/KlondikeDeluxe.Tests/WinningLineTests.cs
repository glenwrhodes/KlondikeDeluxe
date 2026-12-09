using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class WinningLineTests
{
    [Fact]
    public void FindsALineThatWinsGame18_EveryMoveLegal()
    {
        var state = GameState.Deal(18);
        var line = WinningLine.Find(state);

        Assert.NotNull(line);
        foreach (var move in line)
            state = Rules.Apply(state, move);   // throws on an illegal move
        Assert.True(Rules.IsWon(state));
    }

    [Fact]
    public void AWonGameNeedsNoMoves_AStuckOneHasNoLine()
    {
        Assert.Empty(WinningLine.Find(Positions.Won)!);
        Assert.Null(WinningLine.Find(Positions.Stuck));
    }

    [Fact]
    public void UsefulMoves_SendsASafeCardUpAndOffersNothingElse()
    {
        var state = Board.Tableau("A♠", "[3♦] 9♥", "10♣").With(stock: "4♣");

        Assert.Equal([new Move(Pile.Tableau(0), Pile.Foundation(0))], WinningLine.UsefulMoves(state));
    }

    [Fact]
    public void UsefulMoves_LeavesOutShufflesAndTakingCardsDown()
    {
        // 8♥ could go back and forth between the two black nines; 2♣ could come down onto 3♥.
        var state = Board.Tableau("9♠ 8♥", "9♣", "3♥").WithFoundations("", "A♣ 2♣");

        var useful = WinningLine.UsefulMoves(state);

        Assert.DoesNotContain(Move.Tableau(0, 1), useful);
        Assert.DoesNotContain(useful, m => m.From.Kind == PileKind.Foundation);
    }
}

/// <summary>Positions shared by the hint and winning-line tests.</summary>
internal static class Positions
{
    public static readonly string[] Complete =
        ["A♠ 2♠ 3♠ 4♠ 5♠ 6♠ 7♠ 8♠ 9♠ 10♠ J♠ Q♠ K♠", "A♥ 2♥ 3♥ 4♥ 5♥ 6♥ 7♥ 8♥ 9♥ 10♥ J♥ Q♥ K♥",
         "A♣ 2♣ 3♣ 4♣ 5♣ 6♣ 7♣ 8♣ 9♣ 10♣ J♣ Q♣ K♣", "A♦ 2♦ 3♦ 4♦ 5♦ 6♦ 7♦ 8♦ 9♦ 10♦ J♦ Q♦ K♦"];

    /// <summary>Every card on the foundations.</summary>
    public static readonly GameState Won = Board.Tableau().WithFoundations(Complete);

    /// <summary>
    /// Nothing can ever move: 5♥ and 9♣ have nowhere to go, the stock's 3♦ fits nowhere, and
    /// the face-down cards beneath stay covered.
    /// </summary>
    public static readonly GameState Stuck = Board.Tableau("[A♠] 5♥", "[2♠] 9♣").With(stock: "3♦");
}
