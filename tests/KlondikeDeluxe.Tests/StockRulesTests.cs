using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class StockRulesTests
{
    [Fact]
    public void Draw_TurnsTheTopStockCardOntoTheWaste()
    {
        var state = Board.Tableau().With(stock: "4♣ 9♥ J♠", waste: "2♦");

        var after = Rules.Apply(state, Move.Draw);

        Assert.Equal("4♣ 9♥", string.Join(" ", after.Stock));
        Assert.Equal("2♦ J♠", string.Join(" ", after.Waste));
    }

    [Fact]
    public void Draw_NeedsCardsInTheStock()
    {
        Assert.False(Rules.IsLegal(Board.Tableau().With(waste: "2♦"), Move.Draw));
    }

    [Fact]
    public void Recycle_TurnsTheWholeWasteBackOverSoTheStockDealsInTheSameOrder()
    {
        var start = Board.Tableau().With(stock: "4♣ 9♥ J♠");
        var drawn = Rules.Apply(Rules.Apply(Rules.Apply(start, Move.Draw), Move.Draw), Move.Draw);
        Assert.Equal("J♠ 9♥ 4♣", string.Join(" ", drawn.Waste));

        var recycled = Rules.Apply(drawn, Move.Recycle(3));

        Assert.Empty(recycled.Waste);
        Assert.Equal(start.Stock, recycled.Stock);
    }

    [Fact]
    public void Recycle_OnlyWhenTheStockIsEmptyAndTheWasteIsNot()
    {
        Assert.False(Rules.IsLegal(Board.Tableau().With(stock: "4♣", waste: "J♠"), Move.Recycle(1)));
        Assert.False(Rules.IsLegal(Board.Tableau(), Move.Recycle(0)));
        Assert.False(Rules.IsLegal(Board.Tableau().With(waste: "J♠ 9♥"), Move.Recycle(1)));   // must take the whole waste
        Assert.True(Rules.IsLegal(Board.Tableau().With(waste: "J♠ 9♥"), Move.Recycle(2)));
    }

    [Fact]
    public void WasteCard_PlaysOntoTheTableauUnderTheSameRules()
    {
        var state = Board.Tableau("[2♣] 8♠", "8♥").With(waste: "4♣ 7♦");

        Assert.True(Rules.IsLegal(state, Move.WasteToTableau(0)));    // red 7 on black 8
        Assert.False(Rules.IsLegal(state, Move.WasteToTableau(1)));   // red 7 on red 8
        Assert.False(Rules.IsLegal(state, Move.WasteToTableau(2)));   // only a king may fill an empty column

        var after = Rules.Apply(state, Move.WasteToTableau(0));
        Assert.Equal("[2♣] 8♠ 7♦", Board.Show(after, 0));
        Assert.Equal("4♣", string.Join(" ", after.Waste));
    }

    [Fact]
    public void WasteKing_MayFillAnEmptyColumn()
    {
        var state = Board.Tableau("8♠").With(waste: "K♥");

        var after = Rules.Apply(state, Move.WasteToTableau(1));

        Assert.Equal("K♥", Board.Show(after, 1));
        Assert.Empty(after.Waste);
    }

    [Fact]
    public void OnlyTheTopWasteCardMoves()
    {
        var state = Board.Tableau("8♠").With(waste: "7♦ 4♣");

        Assert.False(Rules.IsLegal(state, Move.WasteToTableau(0)));
        Assert.False(Rules.IsLegal(state, new Move(Pile.Waste, Pile.Tableau(0), Count: 2)));
    }

    [Fact]
    public void LegalMoves_IncludeTheWasteCardAndTheStock()
    {
        var drawable = Board.Tableau("8♠").With(stock: "A♣", waste: "7♦");
        Assert.Contains(Move.WasteToTableau(0), Rules.LegalMoves(drawable));
        Assert.Contains(Move.Draw, Rules.LegalMoves(drawable));

        var spent = Board.Tableau("8♠").With(waste: "A♣ 2♣");
        Assert.Contains(Move.Recycle(2), Rules.LegalMoves(spent));
        Assert.DoesNotContain(Move.Draw, Rules.LegalMoves(spent));
    }
}
