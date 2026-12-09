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

    /// <summary>How long a card sent off by a double-click takes to fly to its foundation.</summary>
    public const double SendSeconds = 0.4;

    private enum Phase { Idle, Held, Settling }

    private Phase _phase = Phase.Idle;
    private double _settleSeconds = SettleSeconds;
    private bool _sent;                       // settling after a double-click: rises and lands, rather than dropping from the hand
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
    /// Pick up the top waste or foundation card, or the face-up tableau card under
    /// <paramref name="p"/> and every card on top of it if they form a run that may move
    /// together. Returns true if anything was picked up.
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

        for (int f = 0; f < GameState.FoundationCount; f++)
        {
            var slot = layout.FoundationRect(f);
            if (!slot.Contains(p)) continue;
            if (state.Foundations[f].IsEmpty) return false;
            PickUp([state.Foundations[f][^1]], [slot], Pile.Foundation(f), p, now);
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
        _settleSeconds = SettleSeconds;
        _sent = false;
        Home = settleOn;
        _phase = Phase.Settling;
    }

    /// <summary>
    /// Send cards flying from <paramref name="from"/> (where each is drawn now, bottom of the
    /// run first, at height <paramref name="lift"/>) to the top of <paramref name="to"/>, rising
    /// and landing on the way. Takes over from anything already moving: a double-click's first
    /// click may have just picked the card up and let it go, and an undo may catch cards
    /// still on their way.
    /// </summary>
    public void Send(IReadOnlyList<Card> cards, IReadOnlyList<Rect> from, double lift, Pile to, double now)
    {
        Cards = cards;
        _offsets = from.Select(r => r.TopLeft - from[0].TopLeft).ToArray();
        _cardSize = from[0].Size;
        _releaseTopLeft = from[0].TopLeft;
        _liftAtRelease = lift;
        _releasedAt = now;
        _settleSeconds = SendSeconds;
        _sent = true;
        Home = to;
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
                double t = (now - _releasedAt) / _settleSeconds;
                double e = _sent ? Easing.InOutSine(t) : Easing.OutCubic(t);
                var rects = new Rect[Cards.Count];
                for (int i = 0; i < rects.Length; i++)
                {
                    var from = _releaseTopLeft + _offsets[i];
                    var home = homes[i];
                    rects[i] = new Rect(from.X + (home.X - from.X) * e, from.Y + (home.Y - from.Y) * e, home.Width, home.Height);
                }
                double lift = _liftAtRelease * (1 - e);
                if (_sent) lift = Math.Max(lift, 0.8 * Math.Sin(Math.PI * e));
                return (rects, lift);
            }
            default:
                return null;
        }
    }

    /// <summary>Ends the settle slide once its time is up, whether or not a frame was drawn in between.</summary>
    private void FinishIfDue(double now)
    {
        if (_phase == Phase.Settling && now - _releasedAt >= _settleSeconds)
            Stop();
    }

    /// <summary>Drop whatever is settling: the cards are drawn resting in their pile straight away.</summary>
    public void Stop()
    {
        _phase = Phase.Idle;
        Cards = [];
        _offsets = [];
        Home = default;
    }

    private double HeldLift(double now) => Easing.OutCubic((now - _pressedAt) / LiftSeconds);
}
