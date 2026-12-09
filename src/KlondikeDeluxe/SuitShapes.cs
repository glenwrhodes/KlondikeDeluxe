using System.Windows;
using System.Windows.Media;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>Suit symbols as vector outlines in a 1x1 unit box, scaled to wherever they're drawn.</summary>
public static class SuitShapes
{
    private static readonly Geometry Spade = Deco.Path(
        "M0.5,0 C0.6,0.16 1,0.33 1,0.6 C1,0.78 0.86,0.88 0.72,0.88 C0.63,0.88 0.56,0.84 0.52,0.77 " +
        "Q0.55,0.95 0.76,1 L0.24,1 Q0.45,0.95 0.48,0.77 " +
        "C0.44,0.84 0.37,0.88 0.28,0.88 C0.14,0.88 0,0.78 0,0.6 C0,0.33 0.4,0.16 0.5,0 Z");

    private static readonly Geometry Heart = Deco.Path(
        "M0.5,1 C0.36,0.8 0,0.56 0,0.29 C0,0.11 0.13,0 0.28,0 C0.4,0 0.47,0.08 0.5,0.18 " +
        "C0.53,0.08 0.6,0 0.72,0 C0.87,0 1,0.11 1,0.29 C1,0.56 0.64,0.8 0.5,1 Z");

    /// <summary>Slightly waisted lozenge: the deco take on the diamond.</summary>
    private static readonly Geometry Diamond = Deco.Path(
        "M0.5,0 Q0.64,0.3 0.9,0.5 Q0.64,0.7 0.5,1 Q0.36,0.7 0.1,0.5 Q0.36,0.3 0.5,0 Z");

    /// <summary>Three-leaf club built from circles and a flared stem, unioned into one outline.</summary>
    private static readonly Geometry Club = BuildClub();

    public static Geometry Get(Suit suit) => suit switch
    {
        Suit.Spades => Spade,
        Suit.Hearts => Heart,
        Suit.Diamonds => Diamond,
        _ => Club,
    };

    /// <summary>The suit outline stretched to fill <paramref name="bounds"/>.</summary>
    public static Geometry Place(Suit suit, Rect bounds)
    {
        var g = Get(suit).Clone();
        g.Transform = new MatrixTransform(bounds.Width, 0, 0, bounds.Height, bounds.X, bounds.Y);
        g.Freeze();
        return g;
    }

    /// <summary>
    /// True for the stemmed suits (spade, club). Inlay lines stop above the stem
    /// so they don't cut across it.
    /// </summary>
    public static bool HasStem(Suit suit) => suit is Suit.Spades or Suit.Clubs;

    private static Geometry BuildClub()
    {
        const double r = 0.235;
        Geometry shape = new EllipseGeometry(new Point(0.5, 0.25), r, r);
        shape = Geometry.Combine(shape, new EllipseGeometry(new Point(0.255, 0.585), r, r), GeometryCombineMode.Union, null);
        shape = Geometry.Combine(shape, new EllipseGeometry(new Point(0.745, 0.585), r, r), GeometryCombineMode.Union, null);
        shape = Geometry.Combine(shape, Deco.Polygon(0.5, 0.3, 0.72, 0.62, 0.28, 0.62), GeometryCombineMode.Union, null);
        shape = Geometry.Combine(shape, Deco.Path("M0.47,0.55 L0.53,0.55 Q0.55,0.95 0.76,1 L0.24,1 Q0.45,0.95 0.47,0.55 Z"),
            GeometryCombineMode.Union, null);
        shape.Freeze();
        return shape;
    }
}
