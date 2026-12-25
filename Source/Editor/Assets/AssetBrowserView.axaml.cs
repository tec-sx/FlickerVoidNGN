using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Straylight.Editor.Assets.Characters;
using Straylight.Editor.Assets.Models;
using Straylight.Editor.Controls;
using Straylight.Editor.Core.Menus;

namespace Straylight.Editor.Assets;

/// <summary>
/// The asset browser's folder tree and tiles. A double-click or Enter opens a file or folder, F2 renames, Ctrl+D duplicates and
/// Delete deletes after asking; a group's arrow shows or hides the files named after it; a tile dragged a few pixels can be
/// dropped on a folder (a tile or in the tree) to move it there, or a model on the viewport.
/// Files dropped from outside the editor, or picked with Import, are imported into the folder they land on or the selected one.
/// A click on the selected sound plays it once, or stops it, when no second click follows within the double-click time.
/// </summary>
public sealed partial class AssetBrowserView : UserControl
{
    private const double DragThreshold = 4;

    private static readonly TimeSpan FollowEvery = TimeSpan.FromMilliseconds(50);

    /// <summary>The double-click time where the platform gives none.</summary>
    private static readonly TimeSpan DoubleClickTime = TimeSpan.FromMilliseconds(500);

    private readonly ListBox _list;
    private readonly TreeView _tree;
    private PointerPressedEventArgs? _pressed;
    private AssetEntry? _pressedAsset;
    private bool _pressedSelected;
    private readonly DispatcherTimer _preview;

    public AssetBrowserView()
    {
        AvaloniaXamlLoader.Load(this);
        _list = this.GetControl<ListBox>("AssetList");
        _tree = this.GetControl<TreeView>("FolderTree");
        _list.AddHandler(PointerPressedEvent, HandlePointerPressed, RoutingStrategies.Tunnel);
        _list.AddHandler(PointerMovedEvent, HandlePointerMoved, RoutingStrategies.Tunnel);
        _list.AddHandler(PointerReleasedEvent, HandlePointerReleased, RoutingStrategies.Tunnel);
        _list.AddHandler(DragDrop.DragOverEvent, HandleDragOver);
        _list.AddHandler(DragDrop.DropEvent, HandleDrop);
        _tree.AddHandler(DragDrop.DragOverEvent, HandleDragOver);
        _tree.AddHandler(DragDrop.DropEvent, HandleDrop);
        _tree.KeyDown += HandleTreeKeyDown;
        _preview = new DispatcherTimer { Interval = FollowEvery };
        _preview.Tick += HandlePreviewTick;
    }

    private static TimeSpan Now => TimeSpan.FromMilliseconds(Environment.TickCount64);

    private AssetBrowserViewModel? _listened;

    private AssetBrowserViewModel? Browser => DataContext as AssetBrowserViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        // Each browser is listened to once: a new data context drops the old one's handler rather than stacking another.
        _listened?.PropertyChanged -= HandleBrowserChanged;
        _listened?.ImportRequested -= HandleImportRequested;
        _listened?.NameAsked -= HandleNameAsked;
        _listened = Browser;
        _listened?.PropertyChanged += HandleBrowserChanged;
        _listened?.ImportRequested += HandleImportRequested;
        _listened?.NameAsked += HandleNameAsked;
    }

    private void HandleBrowserChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AssetBrowserViewModel.SelectedFolder) && Browser?.SelectedFolder is { } folder)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => ShowInTree(folder), DispatcherPriority.Loaded);
        }
    }

    /// <summary>Opens the tree down to the folder shown, from the tiles, Up or Back as from the tree, and selects it there.</summary>
    private void ShowInTree(AssetFolder folder)
    {
        if (Browser is not { } browser || browser.SelectedFolder != folder)
        {
            return;
        }

        IReadOnlyList<AssetFolder> ancestors = browser.FindAncestors(folder);
        foreach (AssetFolder ancestor in ancestors)
        {
            if (_tree.TreeContainerFromItem(ancestor) is TreeViewItem item && !item.IsExpanded)
            {
                item.IsExpanded = true;
                item.UpdateLayout();
            }
        }

        _tree.SelectedItem = folder;
        if (_tree.TreeContainerFromItem(folder) is TreeViewItem shown)
        {
            shown.BringIntoView();
        }
    }

    private void HandleDoubleTapped(object? sender, TappedEventArgs e)
    {
        Browser?.CancelClick();
        OpenSelected();
    }

    private void HandlePreviewTick(object? sender, EventArgs e)
    {
        if (Browser?.FollowPreview(Now) != true)
        {
            _preview.Stop();
        }
    }

    /// <summary>A click let go on the tile that was already selected: it plays once a double-click can no longer follow.</summary>
    private void ClickSelected()
    {
        if (Browser is not { } browser)
        {
            return;
        }

        IPlatformSettings? settings = Application.Current?.PlatformSettings;
        TimeSpan doubleClick = settings?.GetDoubleTapTime(PointerType.Mouse) ?? DoubleClickTime;
        browser.ClickSelected(Now, doubleClick);
        _preview.Start();
    }

    private void OpenSelected()
    {
        if (_list.SelectedItem is AssetEntry asset)
        {
            Browser?.OpenCommand.Execute(asset);
        }
    }

    /// <summary>The tile of the file at the path, while the drawer lists it; null otherwise.</summary>
    public Control? FindTile(string path)
    {
        AssetEntry? entry = Browser?.Items.FirstOrDefault(item => item.Path == path);
        if (entry is null)
        {
            return null;
        }

        return _list.ContainerFromItem(entry);
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        // While models import, Escape and Enter on their tiles answer the popup, as they do in it.
        if (Browser?.ModelImport is { } import && ModelImportView.HandleKey(import, e.Key))
        {
            e.Handled = true;
            return;
        }

        if (Browser?.NewCharacter is { } character && NewCharacterView.HandleKey(character, e.Key))
        {
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                OpenSelected();
                e.Handled = true;
                break;
            case Key.F2:
                AskRename();
                e.Handled = true;
                break;
            case Key.Delete:
                AskDelete();
                e.Handled = true;
                break;
            case Key.Back:
                Browser?.UpCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.R when e.KeyModifiers == (KeyModifiers.Alt | KeyModifiers.Shift):
                Browser?.ShowReferencesCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.D when e.KeyModifiers == KeyModifiers.Control:
                Browser?.DuplicateCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    private void HandleExpandClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: AssetEntry entry })
        {
            Browser?.ToggleExpandedCommand.Execute(entry);
            e.Handled = true;
        }
    }

    private void HandleTreeKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.F2:
                HandleRenameFolderClick(sender, e);
                e.Handled = true;
                break;
            case Key.Delete:
                HandleDeleteFolderClick(sender, e);
                e.Handled = true;
                break;
        }
    }

    /// <summary>The header's New: the searchable menu of what can be made in the selected folder.</summary>
    private void HandleNewClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control button && DataContext is AssetBrowserViewModel browser)
        {
            SearchMenu.Show(button, browser.NewChoices, MenuGrouping.Separators);
        }
    }

    /// <summary>The header's Import: the kinds of file to import, each opening a picker of its own files.</summary>
    private void HandleImportClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control button && Browser is { } browser)
        {
            EditorMenus.ShowOptions(button, browser.ImportChoices, MenuGrouping.None);
        }
    }

    private async void HandleImportRequested(AssetImport import)
    {
        if (Browser is not { } browser || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        FilePickerFileType files = new(import.Name) { Patterns = import.Patterns };
        FilePickerOpenOptions options = new() { Title = $"Import {import.Name}", AllowMultiple = true, FileTypeFilter = [files] };
        IReadOnlyList<IStorageFile> picked;
        browser.IsInteracting = true;
        try
        {
            picked = await top.StorageProvider.OpenFilePickerAsync(options);
        }
        finally
        {
            browser.IsInteracting = false;
        }
        List<string> paths = GetLocalPaths(picked);
        if (paths.Count > 0)
        {
            browser.Import(paths);
        }
    }

    private void HandleRenameClick(object? sender, RoutedEventArgs e) => AskRename();

    private void HandleDeleteClick(object? sender, RoutedEventArgs e) => AskDelete();

    private void HandleRenameFolderClick(object? sender, RoutedEventArgs e)
    {
        if (Browser is not { SelectedFolder: { } folder } browser)
        {
            return;
        }

        browser.SelectedAsset = null;
        Control anchor = FindTreeItem(folder);
        ShowRename(anchor, folder.Name);
    }

    private void HandleDeleteFolderClick(object? sender, RoutedEventArgs e)
    {
        if (Browser is not { SelectedFolder: { } folder } browser)
        {
            return;
        }

        browser.SelectedAsset = null;
        Control anchor = FindTreeItem(folder);
        ShowDelete(anchor, $"Delete {folder.Name}, with its source file?");
    }

    private void AskRename()
    {
        if (Browser?.SelectedAsset is not { } asset)
        {
            return;
        }

        Control anchor = FindTile(asset);
        ShowRename(anchor, asset.Name);
    }

    /// <summary>Asks a new file's name by the New button once its menu is gone; Enter makes it and Escape makes nothing.</summary>
    private void HandleNameAsked(AssetType type)
    {
        if (Browser is not { } browser)
        {
            return;
        }

        string name = browser.FindNewName(type);
        Control anchor = this.GetControl<Button>("NewButton");
        Avalonia.Threading.Dispatcher.UIThread.Post(() => ShowName(anchor, name, text => browser.Create(type, text)), DispatcherPriority.Input);
    }

    private void AskDelete()
    {
        if (Browser?.SelectedAsset is not { } asset)
        {
            return;
        }

        Control anchor = FindTile(asset);
        string question = $"Delete {asset.Label}, with its source file?";
        if (asset.Owned.Count > 0)
        {
            question = $"Delete {asset.Name} and the {asset.Owned.Count} files named after it, with their source files?";
        }

        ShowDelete(anchor, question);
    }

    private void ShowRename(Control anchor, string name)
    {
        ShowName(anchor, name, text => Browser?.RenameCommand.Execute(text));
    }

    /// <summary>Shows a box with the name to be written over; Enter gives the name and closes it, and Escape closes it.</summary>
    private void ShowName(Control anchor, string name, Action<string?> give)
    {
        AssetBrowserViewModel? browser = Browser;
        if (browser is null)
        {
            return;
        }

        TextBox box = new() { Text = name, Width = 180 };
        Flyout flyout = new() { Content = box, Placement = PlacementMode.Bottom };
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                flyout.Hide();
                give(box.Text);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                flyout.Hide();
                e.Handled = true;
            }
        };
        flyout.Opened += (_, _) =>
        {
            browser.IsInteracting = true;
            box.Focus();
            box.SelectAll();
        };
        flyout.Closed += HandleRenameClosed;
        flyout.ShowAt(anchor);

        void HandleRenameClosed(object? sender, EventArgs args)
        {
            browser.IsInteracting = false;
        }
    }

    private void ShowDelete(Control anchor, string question)
    {
        Button delete = new() { Content = "Delete", Classes = { "delete" } };
        TextBlock text = new() { Text = question };
        StackPanel panel = new() { Spacing = 4, Children = { text, delete } };
        Flyout flyout = new() { Content = panel, Placement = PlacementMode.Bottom };
        delete.Click += (_, _) =>
        {
            Browser?.DeleteCommand.Execute(null);
            flyout.Hide();
        };
        flyout.ShowAt(anchor);
    }

    private Control FindTile(AssetEntry asset)
    {
        Control? tile = _list.ContainerFromItem(asset);
        return tile ?? _list;
    }

    private Control FindTreeItem(AssetFolder folder)
    {
        Control? item = _tree.TreeContainerFromItem(folder);
        return item ?? _tree;
    }

    private void HandlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        _list.Focus();
        PointerPoint point = e.GetCurrentPoint(this);
        bool left = point.Properties.IsLeftButtonPressed;
        StyledElement? source = e.Source as StyledElement;
        if (e.ClickCount > 1)
        {
            Browser?.CancelClick();
        }

        bool onButton = (source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is not null;
        if (left && !onButton && source?.DataContext is AssetEntry asset)
        {
            _pressed = e;
            _pressedAsset = asset;
            _pressedSelected = e.ClickCount == 1 && Equals(asset, Browser?.SelectedAsset);
        }
    }

    private async void HandlePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pressed is null || _pressedAsset is null)
        {
            return;
        }

        Point start = _pressed.GetPosition(this);
        Point now = e.GetPosition(this);
        Point moved = now - start;
        if (Math.Abs(moved.X) < DragThreshold && Math.Abs(moved.Y) < DragThreshold)
        {
            return;
        }

        PointerPressedEventArgs pressed = _pressed;
        AssetEntry asset = _pressedAsset;
        _pressed = null;
        _pressedAsset = null;
        AssetBrowserViewModel? browser = Browser;
        if (browser is null)
        {
            return;
        }

        DragDropEffects effects = DragDropEffects.None;
        browser.IsInteracting = true;
        try
        {
            effects = await AssetDrag.StartAsync(pressed, asset);
        }
        finally
        {
            browser.EndDrag(effects == DragDropEffects.Copy);
        }
    }

    private void HandlePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_pressedAsset is not null && _pressedSelected)
        {
            ClickSelected();
        }

        _pressedSelected = false;
        _pressed = null;
        _pressedAsset = null;
    }

    private void HandleDragOver(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.TryGetFiles() is { Length: > 0 })
        {
            e.DragEffects = DragDropEffects.Copy;
            e.Handled = true;
            return;
        }

        AssetEntry? dragged = AssetDrag.GetEntry(e.DataTransfer);
        string? folder = GetDropFolder(e);
        bool moves = dragged is not null && folder is not null && folder != dragged.Path;
        e.DragEffects = moves ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void HandleDrop(object? sender, DragEventArgs e)
    {
        AssetEntry? dragged = AssetDrag.GetEntry(e.DataTransfer);
        string? folder = GetDropFolder(e);
        if (e.DataTransfer.TryGetFiles() is { Length: > 0 } files && Browser is { } importer)
        {
            List<string> paths = GetLocalPaths(files);
            string into = folder ?? importer.SelectedFolder?.Path ?? "";
            importer.Import(paths, into);
            e.Handled = true;
            return;
        }

        if (dragged is null || folder is null || Browser is not { } browser)
        {
            return;
        }

        browser.MoveTo(dragged, folder);
        e.Handled = true;
    }

    /// <summary>The local paths of the files among the given storage items, leaving folders out.</summary>
    private static List<string> GetLocalPaths(IEnumerable<IStorageItem> items)
    {
        List<string> paths = [];
        foreach (IStorageItem item in items)
        {
            if (item is IStorageFile && item.TryGetLocalPath() is { } path)
            {
                paths.Add(path);
            }
        }

        return paths;
    }

    /// <summary>The folder under the pointer: a folder tile or a folder in the tree.</summary>
    private static string? GetDropFolder(DragEventArgs e)
    {
        StyledElement? target = e.Source as StyledElement;
        switch (target?.DataContext)
        {
            case AssetEntry tile when tile.Type == AssetTypes.Folder:
                return tile.Path;
            case AssetFolder folder:
                return folder.Path;
            default:
                return null;
        }
    }
}
