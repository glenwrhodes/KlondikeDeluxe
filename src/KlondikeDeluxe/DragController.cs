using System.Windows;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>
/// Picking up and carrying a card (from the waste or the tableau), or a run of cards. Fed only by <see cref="Press"/>,
/// <see cref="Move"/> and <see cref="Release"/> with a timestamp, so the mouse and a
/// recorded script drive it through exactly the same code.
///
/// On release the caller decides which pile the cards now belong to (their new column
/// after a legal drop, where they came from otherwise) and they slide there.
/// </summary>
public sealed class DragController
{
    public const double LiftSeconds = 0.12;
    public const double SettleSeconds = 0.28;

    private enum Phase { Idle, Held, Settling }

    private Phase _phase = Phase.Idle;
    private Vector _grabOffset;               // pointer position minus the bottom card's top-left corner
    private Vector[] _offsets = [];           // each card's top-left relative to the bottom card's, as fanned in the column
    private Size _cardSize;
    private Point _pointer;
    private double _pressedAt, _releasedAt;
    private Point _releaseTopLeft;
    private double _liftAtRelease;

    /// <summary>The cards being carried or settling, bottom of the run first.</summary>
    public IReadOnlyList<Card> Cards { get; private set; } = [];

    /// <summary>The pile the cards belong to: where they came from while held, where they are going while settling.</summary>
    public Pile Home { get; private set; }

    /// <summary>True while cards are held or settling, so the view knows to keep drawing frames.</summary>
    public bool IsActive => _phase != Phase.Idle;

    public bool IsHeld => _phase == Phase.Held;

    /// <summary>Like <see cref="IsActive"/>, but first ends a settle slide whose time is up, even if no frame was drawn.</summary>
    public bool IsBusy(double now)
    {
        FinishIfDue(now);
        return IsActive;
    }

    /// <summary>
    /// Pick up the top waste card, or the face-up tableau card under <paramref name="p"/> and
    /// every card on top of it if they form a run that may move together. Returns true if
    /// anything was picked up.
    /// </summary>
    public bool Press(Point p, double now, GameState state, TableLayout layout)
    {
        FinishIfDue(now);
        if (_phase != Phase.Idle) return false;

        var waste = layout.WasteRect;
        if (waste.Contains(p))
        {
            if (state.Waste.IsEmpty) return false;
            PickUp([state.Waste[^1]], [waste], Pile.Waste, p, now);
            return true;
        }

        for (int col = 0; col < GameState.TableauColumns; col++)
        {
            var cards = state.Tableau[col];
            if (cards.IsEmpty) continue;
            var rects = layout.TableauCardRects(col, cards);

            // Later cards lie on top, so the first hit from the top down is the one under the pointer.
            for (int i = cards.Count - 1; i >= 0; i--)
            {
                if (!rects[i].Contains(p)) continue;
                int count = cards.Count - i;
                if (!Rules.IsMovableRun(cards, count)) return false;

                PickUp(cards.Skip(i).Select(c => c.Card).ToArray(), rects.Skip(i).ToArray(), Pile.Tableau(col), p, now);
                return true;
            }
        }
        return false;
    }

    /// <param name="rects">Where each card lies now, bottom of the run first.</param>
    private void PickUp(Card[] cards, Rect[] rects, Pile home, Point p, double now)
    {
        Cards = cards;
        _offsets = rects.Select(r => r.TopLeft - rects[0].TopLeft).ToArray();
        Home = home;
        _grabOffset = p - rects[0].TopLeft;
        _cardSize = rects[0].Size;
        _pointer = p;
        _pressedAt = now;
        _phase = Phase.Held;
    }

    public void Move(Point p, double now)
    {
        if (_phase == Phase.Held) _pointer = p;
    }

    /// <summary>Where the bottom card of the run would lie (on the table, before lifting) if let go at <paramref name="p"/>.</summary>
    public Rect CardRectAt(Point p) => new(p - _grabOffset, _cardSize);

    /// <summary>Let go: the cards slide from where they were dropped onto the top of <paramref name="settleOn"/>.</summary>
    public void Release(Point p, double now, Pile settleOn)
    {
        if (_phase != Phase.Held) return;
        _pointer = p;
        _releaseTopLeft = p - _grabOffset;
        _liftAtRelease = HeldLift(now);
        _releasedAt = now;
        Home = settleOn;
        _phase = Phase.Settling;
    }

    /// <summary>
    /// Advances to <paramref name="now"/> and says where to draw each moving card and how
    /// high the run is lifted (0 on the table, 1 fully raised). <paramref name="homes"/> are
    /// the cards' resting places at the top of <see cref="Home"/>. Null when nothing is moving.
    /// </summary>
    public (Rect[] Rects, double Lift)? Animate(double now, IReadOnlyList<Rect> homes)
    {
        FinishIfDue(now);
        switch (_phase)
        {
            case Phase.Held:
            {
                var bottom = _pointer - _grabOffset;
                return (_offsets.Select(o => new Rect(bottom + o, _cardSize)).ToArray(), HeldLift(now));
            }
            case Phase.Settling:
            {
                double e = Easing.OutCubic((now - _releasedAt) / SettleSeconds);
                var rects = new Rect[Cards.Count];
                for (int i = 0; i < rects.Length; i++)
                {
                    var from = _releaseTopLeft + _offsets[i];
                    var home = homes[i];
                    rects[i] = new Rect(from.X + (home.X - from.X) * e, from.Y + (home.Y - from.Y) * e, home.Width, home.Height);
                }
                return (rects, _liftAtRelease * (1 - e));
            }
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
            Cards = [];
            _offsets = [];
            Home = default;
        }
    }

    private double HeldLift(double now) => Easing.OutCubic((now - _pressedAt) / LiftSeconds);
}
