using System.Windows;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>
/// Picking up and carrying a card. Fed only by <see cref="Press"/>, <see cref="Move"/> and
/// <see cref="Release"/> with a timestamp, so the mouse and a recorded script drive it
/// through exactly the same code.
///
/// On release the caller decides which column the card now belongs to (its new column
/// after a legal drop, its old one otherwise) and the card slides there.
/// </summary>
public sealed class DragController
{
    public const double LiftSeconds = 0.12;
    public const double SettleSeconds = 0.28;

    private enum Phase { Idle, Held, Settling }

    private Phase _phase = Phase.Idle;
    private Vector _grabOffset;      // pointer position minus the card's top-left corner
    private Size _cardSize;
    private Point _pointer;
    private double _pressedAt, _releasedAt;
    private Point _releaseTopLeft;
    private double _liftAtRelease;

    /// <summary>The card being carried or settling.</summary>
    public Card? Card { get; private set; }

    /// <summary>The column the card belongs to: where it came from while held, where it is going while settling.</summary>
    public int Column { get; private set; } = -1;

    /// <summary>True while a card is held or settling, so the view knows to keep drawing frames.</summary>
    public bool IsActive => _phase != Phase.Idle;

    public bool IsHeld => _phase == Phase.Held;

    /// <summary>Like <see cref="IsActive"/>, but first ends a settle slide whose time is up, even if no frame was drawn.</summary>
    public bool IsBusy(double now)
    {
        FinishIfDue(now);
        return IsActive;
    }

    /// <summary>
    /// Pick up the top card of a column if <paramref name="p"/> is on it and it is face up.
    /// Returns true if a card was picked up.
    /// </summary>
    public bool Press(Point p, double now, GameState state, TableLayout layout)
    {
        FinishIfDue(now);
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
            _cardSize = top.Size;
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

    /// <summary>Where the held card would lie (on the table, before lifting) if let go at <paramref name="p"/>.</summary>
    public Rect CardRectAt(Point p) => new(p - _grabOffset, _cardSize);

    /// <summary>Let go: the card slides from where it was dropped to the top of <paramref name="settleColumn"/>.</summary>
    public void Release(Point p, double now, int settleColumn)
    {
        if (_phase != Phase.Held) return;
        _pointer = p;
        _releaseTopLeft = p - _grabOffset;
        _liftAtRelease = HeldLift(now);
        _releasedAt = now;
        Column = settleColumn;
        _phase = Phase.Settling;
    }

    /// <summary>
    /// Advances to <paramref name="now"/> and says where to draw the moving card and how
    /// high it is lifted (0 on the table, 1 fully raised). <paramref name="home"/> is the
    /// card's resting place in <see cref="Column"/>. Null when nothing is moving.
    /// </summary>
    public (Rect Rect, double Lift)? Animate(double now, Rect home)
    {
        FinishIfDue(now);
        switch (_phase)
        {
            case Phase.Held:
                return (new Rect(_pointer - _grabOffset, home.Size), HeldLift(now));

            case Phase.Settling:
                double e = Easing.OutCubic((now - _releasedAt) / SettleSeconds);
                var from = _releaseTopLeft;
                var at = new Point(from.X + (home.X - from.X) * e, from.Y + (home.Y - from.Y) * e);
                return (new Rect(at, home.Size), _liftAtRelease * (1 - e));

            default:
                return null;
        }
    }

    /// <summary>Ends the settle slide once its time is up, whether or not a frame was drawn in between.</summary>
    private void FinishIfDue(double now)
    {
        if (_phase == Phase.Settling && now - _releasedAt >= SettleSeconds)
        {
            _phase = Phase.Idle;
            Card = null;
            Column = -1;
        }
    }

    private double HeldLift(double now) => Easing.OutCubic((now - _pressedAt) / LiftSeconds);
}
