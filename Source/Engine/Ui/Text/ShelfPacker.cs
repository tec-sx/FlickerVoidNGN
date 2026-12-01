namespace FlickerVoid.Engine.Ui.Text;

/// <summary>
/// Places rectangles on a page in rows (shelves): each goes on the first shelf tall enough with room left, or on a new shelf below,
/// which suits glyphs, whose heights vary little.
/// </summary>
internal sealed class ShelfPacker(int width, int height)
{
    private readonly List<Shelf> _shelves = [];
    private int _top;

    /// <summary>Finds room for a rectangle; false when the page is full.</summary>
    public bool TryPlace(int rectWidth, int rectHeight, out int x, out int y)
    {
        x = 0;
        y = 0;
        if (rectWidth > width || rectHeight > height)
        {
            return false;
        }

        for (int index = 0; index < _shelves.Count; index++)
        {
            Shelf shelf = _shelves[index];
            if (rectHeight <= shelf.Height && shelf.Used + rectWidth <= width)
            {
                x = shelf.Used;
                y = shelf.Top;
                _shelves[index] = shelf with { Used = shelf.Used + rectWidth };
                return true;
            }
        }

        if (_top + rectHeight > height)
        {
            return false;
        }

        x = 0;
        y = _top;
        _shelves.Add(new Shelf(_top, rectHeight, rectWidth));
        _top += rectHeight;
        return true;
    }

    private readonly record struct Shelf(int Top, int Height, int Used);
}
