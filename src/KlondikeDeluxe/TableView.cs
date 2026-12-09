using System.Windows;
using System.Windows.Media;

namespace KlondikeDeluxe;

/// <summary>
/// The game table. Draws everything itself in OnRender so the same element
/// renders identically in the window and offscreen (check and frames modes).
/// For now: the felt and the whole deck laid out as a showcase sheet.
/// </summary>
public sealed class TableView : FrameworkElement
{
    protected override void OnRender(DrawingContext dc)
    {
        Felt.Draw(dc, new Rect(RenderSize));
        DeckSheet.Draw(dc, RenderSize);
    }
}
