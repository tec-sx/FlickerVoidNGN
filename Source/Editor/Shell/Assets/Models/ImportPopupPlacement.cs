using Avalonia;
using Avalonia.Controls;

namespace FlickerVoid.Editor.Assets.Models;

/// <summary>
/// Keeps the import popup over the viewport, just above the content drawer and centred on the chosen model's tile within the
/// column, its notch on the popup's lower edge over the tile; it places them again after each layout, as the popup grows, the
/// drawer moves and the tiles scroll.
/// </summary>
public sealed class ImportPopupPlacement
{
    private const double Margin = 12;

    /// <summary>Between the popup and the drawer, which the notch's point crosses.</summary>
    private const double Gap = 16;

    private readonly Canvas _layer;
    private readonly Control _popup;
    private readonly Control _notch;
    private readonly AssetBrowserView _drawer;

    public ImportPopupPlacement(Canvas layer, Control popup, Control notch, AssetBrowserView drawer)
    {
        _layer = layer;
        _popup = popup;
        _notch = notch;
        _drawer = drawer;
        layer.LayoutUpdated += (_, _) => Place();
    }

    private void Place()
    {
        if (!_layer.IsVisible || _popup.DataContext is not ModelImportViewModel popup)
        {
            return;
        }

        Size layer = _layer.Bounds.Size;
        double bottom = layer.Height - Margin;
        double? tileCentre = null;
        if (_drawer.IsEffectivelyVisible && _drawer.TranslatePoint(default, _layer) is { } drawer)
        {
            bottom = drawer.Y - Gap;
            tileCentre = FindTileCentre(popup.Selected?.Path);
        }

        double maxHeight = Math.Max(bottom - Margin, 0);
        if (_popup.MaxHeight != maxHeight)
        {
            _popup.MaxHeight = maxHeight;
        }

        Size size = _popup.DesiredSize;
        double centre = tileCentre ?? (layer.Width / 2);
        double rightmost = Math.Max(Margin, layer.Width - size.Width - Margin);
        double left = Math.Clamp(centre - (size.Width / 2), Margin, rightmost);
        Move(_popup, left, bottom - size.Height);

        // The notch stays over the popup's straight edge, away from its rounded corners.
        bool notched = tileCentre is not null && centre >= left + Margin && centre <= left + size.Width - Margin;
        _notch.IsVisible = notched;
        Move(_notch, centre - (_notch.Width / 2), bottom - (_notch.Height / 2));
    }

    /// <summary>Where the model's tile is across the layer, while the drawer shows it; null when it doesn't.</summary>
    private double? FindTileCentre(string? path)
    {
        if (path is null || _drawer.FindTile(path) is not { } tile)
        {
            return null;
        }

        Point top = new(tile.Bounds.Width / 2, 0);
        if (tile.TranslatePoint(top, _layer) is not { } centre)
        {
            return null;
        }

        return centre.X;
    }

    private static void Move(Control control, double left, double top)
    {
        if (Canvas.GetLeft(control) != left)
        {
            Canvas.SetLeft(control, left);
        }

        if (Canvas.GetTop(control) != top)
        {
            Canvas.SetTop(control, top);
        }
    }
}
