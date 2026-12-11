using System.Text.Json.Serialization;

namespace Klondike.Core;

/// <summary>
/// The player's record across games. A game counts once a move has been made in it: winning
/// it adds a win, giving it up (dealing another, or closing the game) adds a loss. The current
/// streak is the run of wins since the last loss. Best time and fewest moves come from won games
/// only, and are null until the first win.
/// </summary>
public sealed record Statistics(
    int GamesPlayed = 0,
    int GamesWon = 0,
    int CurrentStreak = 0,
    int BestStreak = 0,
    double? BestTimeSeconds = null,
    int? FewestMoves = null)
{
    public static readonly Statistics Empty = new();

    /// <summary>Share of games won, 0..1 (0 before any game).</summary>
    [JsonIgnore]
    public double WinRate => GamesPlayed == 0 ? 0 : (double)GamesWon / GamesPlayed;

    /// <summary>A game won in <paramref name="seconds"/> with <paramref name="moves"/> moves.</summary>
    public Statistics WithWin(double seconds, int moves)
    {
        int streak = CurrentStreak + 1;
        return this with
        {
            GamesPlayed = GamesPlayed + 1,
            GamesWon = GamesWon + 1,
            CurrentStreak = streak,
            BestStreak = Math.Max(BestStreak, streak),
            BestTimeSeconds = BestTimeSeconds is { } best ? Math.Min(best, seconds) : seconds,
            FewestMoves = FewestMoves is { } fewest ? Math.Min(fewest, moves) : moves,
        };
    }

    /// <summary>A game given up after at least one move: it counts as played, and ends the streak.</summary>
    public Statistics WithLoss() => this with { GamesPlayed = GamesPlayed + 1, CurrentStreak = 0 };

    /// <summary>Could these numbers have come from real games? (A hand-edited or damaged file may say otherwise.)</summary>
    [JsonIgnore]
    public bool IsConsistent =>
        GamesPlayed >= 0 && GamesWon >= 0 && GamesWon <= GamesPlayed
        && CurrentStreak >= 0 && CurrentStreak <= BestStreak && BestStreak <= GamesWon
        && (GamesWon == 0) == (BestTimeSeconds is null) && (GamesWon == 0) == (FewestMoves is null)
        && BestTimeSeconds is not (< 0 or double.NaN or double.PositiveInfinity)
        && FewestMoves is not < 1;
}
