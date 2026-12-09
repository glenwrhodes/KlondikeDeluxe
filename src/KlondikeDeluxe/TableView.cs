using System.Windows;
using System.Windows.Media;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>
/// The game table. Draws everything itself in OnRender so the same element
/// renders identically in the window and offscreen (check and frames modes).
/// For now: the felt and one showcase card in the middle.
/// </summary>
public sealed class TableView : FrameworkElement
{
    public static readonly Card ShowcaseCard = new(Rank.Ace, Suit.Spades);

    /// <summary>Where the showcase card sits for a table of the given size.</summary>
    public static Rect ShowcaseCardRect(Size size) =>
        CardPainter.CardRect(new Point(size.Width / 2, size.Height / 2), size.Height * 0.68);

    protected override void OnRender(DrawingContext dc)
    {
        Felt.Draw(dc, new Rect(RenderSize));
        CardPainter.DrawFace(dc, ShowcaseCard, ShowcaseCardRect(RenderSize));
    }
}
