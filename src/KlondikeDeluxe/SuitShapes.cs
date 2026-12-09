using System.Windows;
using System.Windows.Media;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>Suit symbols as vector outlines in a 1x1 unit box, scaled to wherever they're drawn.</summary>
public static class SuitShapes
{
    private static readonly Geometry Spade = Unit(
        "M0.5,0 C0.6,0.16 1,0.33 1,0.6 C1,0.78 0.86,0.88 0.72,0.88 C0.63,0.88 0.56,0.84 0.52,0.77 " +
        "Q0.55,0.95 0.76,1 L0.24,1 Q0.45,0.95 0.48,0.77 " +
        "C0.44,0.84 0.37,0.88 0.28,0.88 C0.14,0.88 0,0.78 0,0.6 C0,0.33 0.4,0.16 0.5,0 Z");

    /// <summary>The suit outline in unit space. Only spades are drawn so far.</summary>
    public static Geometry Get(Suit suit) => suit switch
    {
        Suit.Spades => Spade,
        _ => throw new NotSupportedException($"{suit} artwork is not drawn yet"),
    };

    /// <summary>The suit outline stretched to fill <paramref name="bounds"/>.</summary>
    public static Geometry Place(Suit suit, Rect bounds)
    {
        var g = Get(suit).Clone();
        g.Transform = new MatrixTransform(bounds.Width, 0, 0, bounds.Height, bounds.X, bounds.Y);
        g.Freeze();
        return g;
    }

    private static Geometry Unit(string pathData)
    {
        var g = Geometry.Parse(pathData);
        g.Freeze();
        return g;
    }
}
