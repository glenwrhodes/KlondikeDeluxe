namespace Klondike.Core;

/// <summary>One move that was played, and the position it was played from.</summary>
public readonly record struct PlayedMove(GameState Before, Move Move);

/// <summary>
/// The game so far: the current position and every move that led to it, so any number of
/// moves can be taken back. Positions are immutable, so undoing a move just returns to the
/// position it was played from (a card it turned over is face down again there).
/// </summary>
public sealed class GameHistory
{
    private readonly List<PlayedMove> _played = [];

    /// <param name="movesMade">For a game already under way: the moves made before <paramref name="start"/>.</param>
    public GameHistory(GameState start, int movesMade = 0)
    {
        Current = start;
        MovesMade = movesMade;
    }

    public GameState Current { get; private set; }

    /// <summary>How many moves can be undone.</summary>
    public int Count => _played.Count;

    /// <summary>The move counter the player sees: every move played, and every one taken back, counts one.</summary>
    public int MovesMade { get; private set; }

    public bool CanUndo => _played.Count > 0;

    /// <summary>Play a legal move and remember it. Throws if the move is not legal.</summary>
    public GameState Play(Move move)
    {
        var next = Rules.Apply(Current, move);
        _played.Add(new PlayedMove(Current, move));
        Current = next;
        MovesMade++;
        return next;
    }

    /// <summary>Take back the last move: returns it, with the position it goes back to. Null if there is nothing to undo.</summary>
    public PlayedMove? Undo()
    {
        if (_played.Count == 0) return null;
        var last = _played[^1];
        _played.RemoveAt(_played.Count - 1);
        Current = last.Before;
        MovesMade++;
        return last;
    }
}
