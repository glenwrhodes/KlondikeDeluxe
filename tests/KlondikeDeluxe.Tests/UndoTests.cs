using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class UndoTests
{
    [Fact]
    public void ANewGameHasNothingToUndo()
    {
        var history = new GameHistory(GameState.Deal(1));

        Assert.False(history.CanUndo);
        Assert.Null(history.Undo());
    }

    [Fact]
    public void UndoTakesMovesBackLastFirst_AllTheWayToTheDeal()
    {
        var deal = GameState.Deal(1);
        var history = new GameHistory(deal);
        var positions = new List<GameState> { deal };
        for (int i = 0; i < 30; i++)
            positions.Add(history.Play(Rules.LegalMoves(history.Current).Last()));   // the last legal move is a draw or a recycle

        for (int i = 30; i > 0; i--)
        {
            Assert.Equal(i, history.Count);
            var undone = history.Undo();
            Assert.Equal(positions[i - 1], undone!.Value.Before);
            Assert.Same(positions[i - 1], history.Current);
        }
        Assert.False(history.CanUndo);
    }

    [Fact]
    public void UndoingADraw_PutsTheCardBackOnTopOfTheStock()
    {
        var history = new GameHistory(Board.Tableau().With(stock: "4♣ 9♥ J♠", waste: "2♦"));
        history.Play(Move.Draw);

        history.Undo();

        Assert.Equal("4♣ 9♥ J♠", string.Join(" ", history.Current.Stock));
        Assert.Equal("2♦", string.Join(" ", history.Current.Waste));
    }

    [Fact]
    public void UndoingARecycle_LaysTheWasteOutAgainInOrder()
    {
        var history = new GameHistory(Board.Tableau().With(waste: "4♣ 9♥ J♠"));
        history.Play(Move.Recycle(3));

        history.Undo();

        Assert.Empty(history.Current.Stock);
        Assert.Equal("4♣ 9♥ J♠", string.Join(" ", history.Current.Waste));
    }

    [Fact]
    public void TheMoveCounter_CountsEveryMoveAndEveryUndo()
    {
        var history = new GameHistory(GameState.Deal(1));
        Assert.Equal(0, history.MovesMade);

        history.Play(Move.Draw);
        history.Play(Move.Draw);
        history.Undo();
        Assert.Equal(3, history.MovesMade);
        Assert.Equal(1, history.Count);

        history.Undo();
        history.Undo();   // nothing left to take back: not a move
        Assert.Equal(4, history.MovesMade);
    }

    [Fact]
    public void UndoingAMoveThatTurnedACardOver_TurnsItFaceDownAgain()
    {
        var history = new GameHistory(Board.Tableau("[K♠] 7♥", "8♣"));
        history.Play(Move.Tableau(0, 1));
        Assert.Equal("K♠", Board.Show(history.Current, 0));

        history.Undo();

        Assert.Equal("[K♠] 7♥", Board.Show(history.Current, 0));
        Assert.Equal("8♣", Board.Show(history.Current, 1));
    }
}
