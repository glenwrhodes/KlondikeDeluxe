using System.Collections.Immutable;
using Klondike.Core;

namespace KlondikeDeluxe.Tests;

/// <summary>
/// Builds a position from text, one string per tableau column, bottom card first.
/// Face-down cards are in brackets: "[K♠] [3♥] 7♦". Missing columns are empty.
/// </summary>
internal static class Board
{
    public static GameState Tableau(params string[] columns)
    {
        var tableau = Enumerable.Range(0, GameState.TableauColumns)
            .Select(i => i < columns.Length ? Column(columns[i]) : ImmutableList<TableauCard>.Empty)
            .ToImmutableArray();
        return new GameState(0, ImmutableList<Card>.Empty, ImmutableList<Card>.Empty,
            Enumerable.Repeat(ImmutableList<Card>.Empty, GameState.FoundationCount).ToImmutableArray(), tableau);
    }

    private static ImmutableList<TableauCard> Column(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.StartsWith('[')
                ? new TableauCard(Card.Parse(t.Trim('[', ']')), FaceUp: false)
                : new TableauCard(Card.Parse(t), FaceUp: true))
            .ToImmutableList();

    public static string Show(GameState state, int column) => string.Join(" ", state.Tableau[column]);
}
