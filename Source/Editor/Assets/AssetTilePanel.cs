using System.Collections.Specialized;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Generators;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Straylight.Editor.Assets;

/// <summary>Recycles the drawer's compact folder rows and preview tiles, with one spare row at either edge.</summary>
public sealed class AssetTilePanel : VirtualizingPanel
{
    private const int FolderWidth = 160;
    private const int FolderHeight = 34;
    private const int FileWidth = 112;
    private const int FileHeight = 124;
    private readonly Dictionary<int, Control> _visible = new Dictionary<int, Control>();
    private readonly Stack<Control> _pool = new Stack<Control>();
    private readonly List<int> _remove = new List<int>();
    private Rect _viewport;
    private int _folders;
    private int _folderColumns = 1;
    private int _fileColumns = 1;
    private int _folderRows;

    public AssetTilePanel()
    {
        EffectiveViewportChanged += ViewportChanged;
    }

    private void ViewportChanged(object? sender, EffectiveViewportChangedEventArgs args)
    {
        if (_viewport != args.EffectiveViewport)
        {
            _viewport = args.EffectiveViewport;
            InvalidateMeasure();
        }
    }

    protected override void OnItemsChanged(IReadOnlyList<object?> items, NotifyCollectionChangedEventArgs args)
    {
        RecycleOutside(0, 0);
        base.OnItemsChanged(items, args);
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = availableSize.Width;
        if (!double.IsFinite(width))
        {
            width = Math.Max(_viewport.Width, FolderWidth);
        }

        _folders = 0;
        while (_folders < Items.Count && ((AssetEntry)Items[_folders]!).Type == AssetTypes.Folder)
        {
            _folders++;
        }

        _folderColumns = Math.Max(1, (int)width / FolderWidth);
        _fileColumns = Math.Max(1, (int)width / FileWidth);
        _folderRows = (_folders + _folderColumns - 1) / _folderColumns;
        int fileRows = (Items.Count - _folders + _fileColumns - 1) / _fileColumns;
        int height = _folderRows * FolderHeight + fileRows * FileHeight;
        double top = Math.Clamp(_viewport.Top, 0, height);
        double bottom = Math.Clamp(_viewport.Bottom, top, height);
        int first = FirstInRow(top, -1);
        int end = FirstInRow(bottom, 2);
        RecycleOutside(first, end);
        for (int i = first; i < end; i++)
        {
            Control control = Realize(i);
            Rect bounds = Cell(i);
            control.Measure(bounds.Size);
        }

        return new Size(width, height);
    }

    private int FirstInRow(double y, int offset)
    {
        int folderHeight = _folderRows * FolderHeight;
        int row = y < folderHeight ? (int)y / FolderHeight : _folderRows + (int)(y - folderHeight) / FileHeight;
        row += offset;
        int index = row < _folderRows ? row * _folderColumns : _folders + (row - _folderRows) * _fileColumns;
        return Math.Clamp(index, 0, Items.Count);
    }

    private Rect Cell(int index)
    {
        if (index < _folders)
        {
            return new Rect(index % _folderColumns * FolderWidth, index / _folderColumns * FolderHeight, FolderWidth, FolderHeight);
        }

        int file = index - _folders;
        int y = _folderRows * FolderHeight + file / _fileColumns * FileHeight;
        return new Rect(file % _fileColumns * FileWidth, y, FileWidth, FileHeight);
    }

    private void RecycleOutside(int first, int end)
    {
        _remove.Clear();
        foreach (int index in _visible.Keys)
        {
            if (index < first || index >= end)
            {
                _remove.Add(index);
            }
        }

        foreach (int index in _remove)
        {
            Control tile = _visible[index];
            _visible.Remove(index);
            ItemContainerGenerator!.ClearItemContainer(tile);
            tile.IsVisible = false;
            _pool.Push(tile);
        }
    }

    private Control Realize(int index)
    {
        if (_visible.TryGetValue(index, out Control? tile))
        {
            return tile;
        }

        ItemContainerGenerator generator = ItemContainerGenerator!;
        object item = Items[index]!;
        generator.NeedsContainer(item, index, out object? key);
        bool reused = _pool.TryPop(out tile);
        if (tile is null)
        {
            tile = generator.CreateContainer(item, index, key);
        }

        _visible.Add(index, tile);
        generator.PrepareItemContainer(tile, item, index);
        if (!reused)
        {
            AddInternalChild(tile);
        }

        tile.IsVisible = true;
        generator.ItemContainerPrepared(tile, item, index);
        return tile;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (KeyValuePair<int, Control> pair in _visible)
        {
            Rect cell = Cell(pair.Key);
            pair.Value.Arrange(cell);
        }

        return finalSize;
    }

    protected override Control? ScrollIntoView(int index)
    {
        if (index < 0 || index >= Items.Count)
        {
            return null;
        }

        Rect bounds = Cell(index);
        Control tile = Realize(index);
        tile.Measure(bounds.Size);
        tile.Arrange(bounds);
        tile.BringIntoView();
        return tile;
    }

    protected override Control? ContainerFromIndex(int index)
    {
        return _visible.GetValueOrDefault(index);
    }

    protected override int IndexFromContainer(Control container)
    {
        foreach (KeyValuePair<int, Control> pair in _visible)
        {
            if (pair.Value == container)
            {
                return pair.Key;
            }
        }

        return -1;
    }

    protected override IEnumerable<Control> GetRealizedContainers()
    {
        return _visible.Values;
    }

    protected override IInputElement? GetControl(NavigationDirection direction, IInputElement? from, bool wrap)
    {
        if (Items.Count == 0)
        {
            return null;
        }

        Control? source = from as Control;
        int index = source is null ? -1 : IndexFromContainer(source);
        int columns = index < _folders ? _folderColumns : _fileColumns;
        int next;
        switch (direction)
        {
            case NavigationDirection.First: next = 0; break;
            case NavigationDirection.Last: next = Items.Count - 1; break;
            case NavigationDirection.Previous:
            case NavigationDirection.Left: next = index - 1; break;
            case NavigationDirection.Next:
            case NavigationDirection.Right: next = index + 1; break;
            case NavigationDirection.Up: next = index - columns; break;
            case NavigationDirection.Down: next = index + columns; break;
            case NavigationDirection.PageUp: next = FirstInRow(_viewport.Top - _viewport.Height, 0); break;
            case NavigationDirection.PageDown: next = FirstInRow(_viewport.Bottom, 0); break;
            default: return null;
        }

        if (index < 0 && direction != NavigationDirection.Last)
        {
            next = 0;
        }

        next = Math.Clamp(next, 0, Items.Count - 1);
        return ScrollIntoView(next);
    }
}
