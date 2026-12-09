using System.Windows;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>
/// Picking up and carrying a card. Fed only by <see cref="Press"/>, <see cref="Move"/> and
/// <see cref="Release"/> with a timestamp, so the mouse and a recorded script drive it
/// through exactly the same code.
///
/// For now there are no rules: whatever happens, a released card slides back home.
/// </summary>
public sealed class DragController
{
    public const double LiftSeconds = 0.12;
    public const double ReturnSeconds = 0.28;

    private enum Phase { Idle, Held, Returning }

    private Phase _phase = Phase.Idle;
    private Vector _grabOffset;      // pointer position minus the card's top-left corner
    private Point _pointer;
    private double _pressedAt, _releasedAt;
    private Point _releaseTopLeft;
    private double _liftAtRelease;

    /// <summary>The card being carried or sliding home, and the column it belongs to.</summary>
    public Card? Card { get; private set; }
    public int Column { get; private set; } = -1;

    /// <summary>True while anything is moving, so the view knows to keep drawing frames.</summary>
    public bool IsActive => _phase != Phase.Idle;

    /// <summary>
    /// Pick up the top card of a column if <paramref name="p"/> is on it and it is face up.
    /// Returns true if a card was picked up.
    /// </summary>
    public bool Press(Point p, double now, GameState state, TableLayout layout)
    {
        if (_phase != Phase.Idle) return false;

        for (int col = 0; col < GameState.TableauColumns; col++)
        {
            var cards = state.Tableau[col];
            if (cards.IsEmpty || !cards[^1].FaceUp) continue;

            var top = layout.TableauCardRects(col, cards)[^1];
            if (!top.Contains(p)) continue;

            Card = cards[^1].Card;
            Column = col;
            _grabOffset = p - top.TopLeft;
            _pointer = p;
            _pressedAt = now;
            _phase = Phase.Held;
            return true;
        }
        return false;
    }

    public void Move(Point p, double now)
    {
        if (_phase == Phase.Held) _pointer = p;
    }

    /// <summary>Let go: the card starts sliding back to where it came from.</summary>
    public void Release(Point p, double now)
    {
        if (_phase != Phase.Held) return;
        _pointer = p;
        _releaseTopLeft = p - _grabOffset;
        _liftAtRelease = HeldLift(now);
        _releasedAt = now;
        _phase = Phase.Returning;
    }

    /// <summary>
    /// Advances to <paramref name="now"/> and says where to draw the moving card and how
    /// high it is lifted (0 on the table, 1 fully raised). Null when nothing is moving.
    /// The return slide ends here once its time is up.
    /// </summary>
    public (Rect Rect, double Lift)? Animate(double now, Rect home)
    {
        switch (_phase)
        {
            case Phase.Held:
                return (new Rect(_pointer - _grabOffset, home.Size), HeldLift(now));

            case Phase.Returning:
                double t = (now - _releasedAt) / ReturnSeconds;
                if (t >= 1)
                {
                    _phase = Phase.Idle;
                    Card = null;
                    Column = -1;
                    return null;
                }
                double e = Easing.OutCubic(t);
                var from = _releaseTopLeft;
                var at = new Point(from.X + (home.X - from.X) * e, from.Y + (home.Y - from.Y) * e);
                return (new Rect(at, home.Size), _liftAtRelease * (1 - e));

            default:
                return null;
        }
    }

    private double HeldLift(double now) => Easing.OutCubic((now - _pressedAt) / LiftSeconds);
}
