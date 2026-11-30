using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

using Avalonia.Media;

using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Editor.Music;

/// <summary>The music editor's side column: the Layer, Cue and Marker tabs over the lists of sounds and arrangements.</summary>
public partial class MusicSideView : UserControl
{
    private PointerPressedEventArgs? _pressed;

    public MusicSideView()
    {
        InitializeComponent();
        ShotsCard.AddHandler(DragDrop.DragOverEvent, HandleShotDragOver);
        ShotsCard.AddHandler(DragDrop.DropEvent, HandleShotDrop);
    }

    private static void HandleShotDragOver(object? sender, DragEventArgs args)
    {
        args.DragEffects = SoundDrag.GetPath(args.DataTransfer) is not null ? DragDropEffects.Copy : DragDropEffects.None;
        args.Handled = true;
    }

    /// <summary>Adds a shot of a sound dropped on the Shots card.</summary>
    private void HandleShotDrop(object? sender, DragEventArgs args)
    {
        string? path = SoundDrag.GetPath(args.DataTransfer);
        if (path is not null && Editor is { } editor)
        {
            editor.AddShot(path);
            args.Handled = true;
        }
    }

    private MusicEditorViewModel? Editor => DataContext as MusicEditorViewModel;

    private void HandlePush(object? sender, RoutedEventArgs args)
    {
        if (sender is Control { DataContext: SoundItem item } && Editor is { } editor)
        {
            editor.Transport.PushCommand.Execute(item.Path);
        }
    }

    /// <summary>Puts a double-clicked sound on the selected layer at the cursor, or on a new layer.</summary>
    /// <summary>Plays the sound double-clicked, or stops it when it plays, as its play button does.</summary>
    private void HandleSoundDoubleTapped(object? sender, TappedEventArgs args)
    {
        if (args.Source is not Visual { DataContext: SoundItem item } source || Editor is not { } editor)
        {
            return;
        }

        // A double-click on the play button is two clicks of it already.
        if (source.FindAncestorOfType<Button>(true) is not null)
        {
            return;
        }

        editor.SoundList.TogglePlay(item);
    }

    private void HandleSoundPlay(object? sender, RoutedEventArgs args)
    {
        if (sender is Control { DataContext: SoundItem item } && Editor is { } editor)
        {
            editor.SoundList.TogglePlay(item);
        }
    }

    /// <summary>Shows a group's sounds, or all again when the shown group's pill is clicked.</summary>
    private void HandlePillClick(object? sender, RoutedEventArgs args)
    {
        if (sender is not Control { DataContext: GroupPill pill } || Editor is not { } editor)
        {
            return;
        }

        GroupPill shown = pill;
        if (pill.IsSelected && pill.IsGroup)
        {
            shown = editor.SoundList.Pills[0];
        }

        editor.SoundList.ShowGroup(shown);
    }

    private void HandleRenameGroup(object? sender, RoutedEventArgs args)
    {
        if (sender is Control { DataContext: GroupPill { IsGroup: true } pill } && Editor is { } editor)
        {
            _ = editor.RenameGroup(pill.Group);
        }
    }

    private void HandleDeleteGroup(object? sender, RoutedEventArgs args)
    {
        if (sender is Control { DataContext: GroupPill { IsGroup: true } pill } && Editor is { } editor)
        {
            _ = editor.DeleteGroup(pill.Group);
        }
    }

    private void HandleAddGroup(object? sender, RoutedEventArgs args)
    {
        if (Editor is { } editor)
        {
            _ = editor.NewGroup([]);
        }
    }

    private void HandleSoundsSelected(object? sender, SelectionChangedEventArgs args)
    {
        if (sender is ListBox box && Editor is { } editor)
        {
            List<string> paths = [.. box.SelectedItems?.OfType<SoundItem>().Select(item => item.Path) ?? []];
            editor.SoundList.SelectedPaths = paths;
        }
    }

    /// <summary>
    /// Fills the menu of the sounds picked (design 10, with one group per sound): how many, Play, Set group with a tick on the group
    /// all of them are in and a dash on one some are in, then New group; Remove from group; and Show in Content.
    /// </summary>
    private void HandleSoundMenuOpening(object? sender, EventArgs args)
    {
        if (sender is not MenuFlyout menu || Editor is not { } editor)
        {
            return;
        }

        IReadOnlyList<string> paths = editor.SoundList.SelectedPaths;
        menu.Items.Clear();
        if (paths.Count == 0)
        {
            menu.Items.Add(new MenuItem { Header = "Pick sounds to group them", IsEnabled = false });
            return;
        }

        string count = paths.Count == 1 ? "1 sound" : $"{paths.Count} sounds";
        menu.Items.Add(new MenuItem { Header = count, IsEnabled = false, Classes = { "caption" } });
        MenuItem play = MakeItem("Play", LucideIcons.Play);
        play.Click += (_, _) => PlayPath(editor, paths[0]);
        menu.Items.Add(play);
        MenuItem put = MakeItem("Put on the layer", LucideIcons.Add);
        put.IsEnabled = paths.Count == 1;
        put.Click += (_, _) => _ = editor.DropOnSelected(paths[0]);
        menu.Items.Add(put);
        MenuItem setGroup = MakeItem("Set group", LucideIcons.Group);
        foreach (GroupMenuItem group in editor.SoundList.MenuFor([.. paths]))
        {
            MenuItem item = MakeGroupItem(group);
            Tag tag = group.Group;
            item.Click += (_, _) => editor.SetGroup([.. paths], tag);
            setGroup.Items.Add(item);
        }

        setGroup.Items.Add(new Separator());
        MenuItem newGroup = MakeItem("New group", LucideIcons.Add);
        newGroup.Click += (_, _) => _ = editor.NewGroup([.. paths]);
        setGroup.Items.Add(newGroup);
        menu.Items.Add(setGroup);
        MenuItem remove = MakeItem("Remove from group", LucideIcons.FolderMinus);
        remove.IsEnabled = paths.Any(path => editor.Groups.GroupOf(path).IsValid);
        remove.Click += (_, _) => _ = editor.RemoveFromGroup([.. paths]);
        menu.Items.Add(remove);
        menu.Items.Add(new Separator());
        MenuItem reveal = MakeItem("Show in Content", LucideIcons.FolderOpen);
        reveal.Click += (_, _) => editor.Reveal(paths[0]);
        menu.Items.Add(reveal);
        MenuItem delete = MakeItem("Delete", LucideIcons.Delete);
        delete.Classes.Add("warning");
        delete.Click += (_, _) => _ = editor.DeleteSounds([.. paths]);
        menu.Items.Add(delete);
    }

    private static void PlayPath(MusicEditorViewModel editor, string path)
    {
        SoundItem? item = editor.SoundList.Sounds.FirstOrDefault(sound => sound.Path == path);
        if (item is not null)
        {
            editor.SoundList.TogglePlay(item);
        }
    }

    private static MenuItem MakeItem(string header, Geometry icon)
    {
        return new MenuItem { Header = header, Icon = new PathIcon { Data = icon } };
    }

    /// <summary>A group in the Set group menu: a tick when all the sounds picked are in it, a dash when some are, else a dot, and how many.</summary>
    private static MenuItem MakeGroupItem(GroupMenuItem group)
    {
        MenuItem item = new() { Header = group.Name, InputGesture = null };
        if (group.Tick == GroupTick.All)
        {
            item.Icon = new PathIcon { Data = LucideIcons.Check };
        }
        else if (group.Tick == GroupTick.Some)
        {
            item.Icon = new PathIcon { Data = LucideIcons.Minus };
        }
        else
        {
            item.Icon = new PathIcon { Data = LucideIcons.Dot, Classes = { "faint" } };
        }

        if (group.Note.Length > 0)
        {
            item.Header = new DockPanel
            {
                Children =
                {
                    new TextBlock { Text = group.Note, Classes = { "hint", "small" }, Margin = new Thickness(16, 0, 0, 0), [DockPanel.DockProperty] = Dock.Right },
                    new TextBlock { Text = group.Name },
                },
            };
        }

        return item;
    }

    private void HandleArrangementDoubleTapped(object? sender, TappedEventArgs args)
    {
        if (sender is ListBox { SelectedItem: SoundItem item } && Editor is { } editor)
        {
            editor.OpenFile(item.Path);
        }
    }

    /// <summary>Keeps a left press on a sound, which a move while it is held turns into a drag.</summary>
    private void HandleItemPressed(object? sender, PointerPressedEventArgs args)
    {
        _pressed = null;
        if (sender is Control control && args.GetCurrentPoint(control).Properties.IsLeftButtonPressed)
        {
            _pressed = args;
        }
    }

    private async void HandleItemMoved(object? sender, PointerEventArgs args)
    {
        if (_pressed is null || sender is not Control { DataContext: SoundItem item } control)
        {
            return;
        }

        if (!args.GetCurrentPoint(control).Properties.IsLeftButtonPressed)
        {
            _pressed = null;
            return;
        }

        Point start = _pressed.GetPosition(control);
        Point now = args.GetPosition(control);
        if (Math.Abs(now.X - start.X) < 5 && Math.Abs(now.Y - start.Y) < 5)
        {
            return;
        }

        PointerPressedEventArgs pressed = _pressed;
        _pressed = null;
        await SoundDrag.StartAsync(pressed, item.Path);
    }

    private async void HandleImport(object? sender, RoutedEventArgs args)
    {
        if (Editor is not { } editor || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        FilePickerOpenOptions options = new()
        {
            Title = "Import sound files",
            AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType("Sound files") { Patterns = ["*.wav", "*.ogg"] }],
        };
        IReadOnlyList<IStorageFile> picked = await top.StorageProvider.OpenFilePickerAsync(options);
        List<string> paths = [];
        foreach (IStorageFile file in picked)
        {
            if (file.TryGetLocalPath() is { } local)
            {
                paths.Add(local);
            }
        }

        if (paths.Count > 0)
        {
            editor.Import(paths);
        }
    }
}
