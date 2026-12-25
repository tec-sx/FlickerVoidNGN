using Entity = Straylight.Editor.Game.SceneEntity;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

using Straylight.Editor.Controls;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Scenes;

namespace Straylight.Editor.Scenes;

/// <summary>
/// The scene outline: keeps the tree's selection and the editor's in step, offers folder options on right-click, renames folders
/// in place (F2), deletes with Delete, moves dragged items into folders and nests dragged entities under the entity they land on. Refreshes twice a second, so renames in the inspector appear.
/// </summary>
public sealed partial class SceneTreeView : UserControl
{
    private const double DragThreshold = 4;

    private static readonly DataFormat<SceneTreeItem[]> Format = DataFormat.CreateInProcessFormat<SceneTreeItem[]>("FlickerVoid.SceneItems");

    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly TreeView _tree;
    private SceneTreeViewModel? _watched;
    private bool _syncing;
    private PointerPressedEventArgs? _pressed;

    public SceneTreeView()
    {
        AvaloniaXamlLoader.Load(this);
        _tree = this.GetControl<TreeView>("Tree");
        _refresh.Tick += HandleRefreshTick;
        _tree.SelectionChanged += HandleTreeSelectionChanged;
        _tree.KeyDown += HandleKeyDown;
        _tree.AddHandler(PointerPressedEvent, HandlePointerPressed, RoutingStrategies.Tunnel);
        _tree.AddHandler(PointerMovedEvent, HandlePointerMoved, RoutingStrategies.Tunnel);
        _tree.AddHandler(PointerReleasedEvent, HandlePointerReleased, RoutingStrategies.Tunnel);
        _tree.AddHandler(DragDrop.DragOverEvent, HandleDragOver);
        _tree.AddHandler(DragDrop.DropEvent, HandleDrop);
    }

    private SceneTreeViewModel? Outline => DataContext as SceneTreeViewModel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _refresh.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _refresh.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_watched is not null)
        {
            _watched.PropertyChanged -= HandleOutlineChanged;
        }

        _watched = Outline;
        if (_watched is not null)
        {
            _watched.PropertyChanged += HandleOutlineChanged;
            ShowSelection();
        }
    }

    private void HandleRefreshTick(object? sender, EventArgs e)
    {
        Outline?.Refresh();
    }

    private void HandleOutlineChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SceneTreeViewModel.SelectedItems) or nameof(SceneTreeViewModel.Items))
        {
            Dispatcher.UIThread.Post(ShowSelection);
        }
    }

    private void ShowSelection()
    {
        if (Outline is not { } outline)
        {
            return;
        }

        // The view sets its items itself: a new list makes the tree drop its selection, which must not read as the user's choice.
        _syncing = true;
        try
        {
            if (!ReferenceEquals(_tree.ItemsSource, outline.Items))
            {
                _tree.ItemsSource = outline.Items;
            }

            _tree.SelectedItems.Clear();
            foreach (SceneTreeItem item in outline.SelectedItems)
            {
                _tree.SelectedItems.Add(item);
            }
        }
        finally
        {
            _syncing = false;
        }

        if (outline.SelectedItems.LastOrDefault() is { } last)
        {
            Dispatcher.UIThread.Post(() => _tree.TreeContainerFromItem(last)?.BringIntoView(), DispatcherPriority.Loaded);
        }
    }

    private void HandleTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncing || Outline is not { } outline)
        {
            return;
        }

        SceneTreeItem[] chosen = [.. _tree.SelectedItems.OfType<SceneTreeItem>()];
        outline.Choose(chosen);
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.F2:
                RenameChosen();
                e.Handled = true;
                break;
            case Key.Delete:
                DeleteChosen();
                e.Handled = true;
                break;
        }
    }

    private SceneTreeItem? ChosenFolder => _tree.SelectedItems.OfType<SceneTreeItem>().LastOrDefault(item => item.IsFolder);

    private void ShowOptions()
    {
        if (Outline is not { } outline)
        {
            return;
        }

        SceneTreeItem? folder = ChosenFolder;
        SceneTreeItem? last = _tree.SelectedItems.OfType<SceneTreeItem>().LastOrDefault();
        string? parent = folder?.Path ?? (last is { IsFolder: false, Path.Length: > 0 } ? last.Path : null);
        List<MenuChoice> choices = [];
        if (EditorMenus.GetAddChoices(this) is not null)
        {
            choices.Add(EditorMenus.AddEntry(this, "Add Entity…"));
        }

        choices.Add(new MenuChoice("New Folder", () => outline.CreateFolder(parent), "Folder", "NewFolder"));
        if (folder is not null)
        {
            choices.Add(new MenuChoice("Rename Folder", RenameChosenFolder, "Folder", "Rename", "F2"));
            choices.Add(new MenuChoice("Remove Folder", () => outline.DeleteFolder(folder.Path), "Folder", "Remove"));
        }

        if (last is not null)
        {
            if (_tree.SelectedItems.OfType<SceneTreeItem>().Any(item => item.IsNested))
            {
                choices.Add(new MenuChoice("Take Off Parent", () => outline.MoveTo(GetChosenEntities(), last.Path), "Nesting", "Up"));
            }

            if (folder is null && last.Entity is not null)
            {
                choices.Add(new MenuChoice("Rename", RenameChosen, "Edit", "Rename", "F2"));
                choices.Add(new MenuChoice("Save as Template", () => outline.SaveAsTemplate(last), "Edit", "Save"));
            }

            choices.Add(new MenuChoice("Hide", () => outline.HideSelectedCommand.Execute(null), "View", "Invisible"));
            choices.Add(new MenuChoice("Show", () => outline.ShowSelectedCommand.Execute(null), "View", "Visible"));
            choices.Add(new MenuChoice("Move to Top", () => outline.MoveTo(GetChosenEntities(), null), "Folder", "Up"));
            choices.Add(new MenuChoice("Delete", DeleteChosen, "Edit", "Delete", "Delete"));
        }

        EditorMenus.ShowOptions(_tree, choices, MenuGrouping.Separators);
    }

    private IEnumerable<Entity> GetChosenEntities()
    {
        return _tree.SelectedItems.OfType<SceneTreeItem>().SelectMany(item => item.GetEntities()).Distinct().ToList();
    }

    /// <summary>Deletes the chosen entities and folders with everything in them.</summary>
    private void DeleteChosen()
    {
        if (Outline is not { } outline || DataContext is null)
        {
            return;
        }

        SceneTreeItem[] chosen = [.. _tree.SelectedItems.OfType<SceneTreeItem>()];
        foreach (SceneTreeItem folder in chosen.Where(item => item.IsFolder))
        {
            outline.DeleteFolder(folder.Path);
        }

        DeleteRequested?.Invoke();
    }

    /// <summary>Raised to delete the selected entities, which the viewport does.</summary>
    public event Action? DeleteRequested;

    /// <summary>Renames the chosen folder, or else the last chosen entity.</summary>
    private void RenameChosen()
    {
        if (ChosenFolder is not null)
        {
            RenameChosenFolder();
            return;
        }

        if (_tree.SelectedItems.OfType<SceneTreeItem>().LastOrDefault() is not { Entity: not null } item || Outline is not { } outline)
        {
            return;
        }

        ShowRename(item, name => outline.RenameEntity(item, name));
    }

    private void RenameChosenFolder()
    {
        if (ChosenFolder is not { } folder || Outline is not { } outline)
        {
            return;
        }

        ShowRename(folder, name =>
        {
            outline.RenameFolder(folder.Path, name);
            return true;
        });
    }

    /// <summary>Shows a box under the item to type its new name in; Enter renames, and the box stays while the name is refused.</summary>
    private void ShowRename(SceneTreeItem item, Func<string, bool> rename)
    {
        Control anchor = _tree.TreeContainerFromItem(item) ?? _tree;
        TextBox box = new() { Text = item.Name, Width = 180 };
        Flyout flyout = new() { Content = box, Placement = PlacementMode.Bottom };
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                if (rename(box.Text ?? ""))
                {
                    flyout.Hide();
                }
                else
                {
                    box.SelectAll();
                }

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
            box.Focus();
            box.SelectAll();
        };
        flyout.ShowAt(anchor);
    }

    private void HandlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        PointerPoint point = e.GetCurrentPoint(_tree);
        if (point.Properties.IsLeftButtonPressed && (e.Source as StyledElement)?.DataContext is SceneTreeItem)
        {
            _pressed = e;
        }
    }

    private async void HandlePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pressed is null)
        {
            return;
        }

        Point start = _pressed.GetPosition(_tree);
        Point now = e.GetPosition(_tree);
        if (Math.Abs(now.X - start.X) < DragThreshold && Math.Abs(now.Y - start.Y) < DragThreshold)
        {
            return;
        }

        PointerPressedEventArgs pressed = _pressed;
        _pressed = null;
        SceneTreeItem[] dragged = [.. _tree.SelectedItems.OfType<SceneTreeItem>()];
        if (dragged.Length == 0)
        {
            return;
        }

        DataTransfer transfer = new();
        transfer.Add(DataTransferItem.Create(Format, dragged));
        await DragDrop.DoDragDropAsync(pressed, transfer, DragDropEffects.Move);
    }

    private void HandlePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _pressed = null;
        if (e.InitialPressMouseButton == MouseButton.Right)
        {
            if ((e.Source as StyledElement)?.DataContext is SceneTreeItem item && !_tree.SelectedItems.Contains(item))
            {
                _tree.SelectedItems.Clear();
                _tree.SelectedItems.Add(item);
            }

            ShowOptions();
            e.Handled = true;
        }
    }

    private void HandleDragOver(object? sender, DragEventArgs e)
    {
        bool items = e.DataTransfer.TryGetValue(Format) is not null;
        e.DragEffects = items ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    /// <summary>
    /// Nests the dragged entities under the entity dropped on; otherwise moves the dragged items into the folder dropped on, or the
    /// top, taking entities off their parents.
    /// </summary>
    private void HandleDrop(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.TryGetValue(Format) is not { } dragged || Outline is not { } outline)
        {
            return;
        }

        SceneTreeItem? target = (e.Source as StyledElement)?.DataContext as SceneTreeItem;
        if (target?.Entity is { } parent)
        {
            IEnumerable<Entity> nested = dragged.Where(item => item.Entity is { } entity && entity != parent).Select(item => item.Entity!);
            outline.Nest(nested, parent);
            e.Handled = true;
            return;
        }

        string? folder = target?.Path;

        List<Entity> entities = [];
        foreach (SceneTreeItem item in dragged)
        {
            if (item.IsFolder && folder is not null && (folder == item.Path || folder.StartsWith(item.Path + "/", StringComparison.Ordinal)))
            {
                continue;
            }

            if (item.IsFolder)
            {
                string moved = folder is null ? item.Name : $"{folder}/{item.Name}";
                outline.RenameFolderPath(item.Path, moved);
            }
            else if (item.Entity is { } entity)
            {
                entities.Add(entity);
            }
        }

        outline.MoveTo(entities, folder);
        e.Handled = true;
    }
}
