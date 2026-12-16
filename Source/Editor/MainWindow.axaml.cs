using System;
using System.Collections.Generic;

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;

using Straylight.Editor.Projects;
using Straylight.Editor.Shell;

namespace Straylight.Editor;

/// <summary>
/// The editor's window: the bar, the scene's outline and the content, the viewport and the inspector. Its keys work while no text is
/// typed and no game plays: Q W E R choose the tool, F frames, Delete, Ctrl+D copies, Ctrl+Shift+N adds, Ctrl+Z and Ctrl+Y undo
/// and redo, Ctrl+P plays and stops.
/// </summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
    }

    private MainViewModel? Model
    {
        get { return DataContext as MainViewModel; }
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        MainViewModel? model = Model;
        if (model is null)
        {
            return;
        }

        bool control = (e.KeyModifiers & KeyModifiers.Control) != 0;
        bool shift = (e.KeyModifiers & KeyModifiers.Shift) != 0;
        if (control && e.Key == Key.P)
        {
            model.PlayCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (model.IsPlaying || FocusManager is null || FocusManager.GetFocusedElement() is TextBox)
        {
            return;
        }

        bool handled = true;
        if (control && e.Key == Key.Z && !shift)
        {
            model.UndoCommand.Execute(null);
        }
        else if (control && (e.Key == Key.Y || (e.Key == Key.Z && shift)))
        {
            model.RedoCommand.Execute(null);
        }
        else if (control && e.Key == Key.D)
        {
            model.DuplicateCommand.Execute(null);
        }
        else if (control && shift && e.Key == Key.N)
        {
            model.AddCommand.Execute(null);
        }
        else if (control || (e.KeyModifiers & KeyModifiers.Alt) != 0)
        {
            handled = false;
        }
        else if (e.Key == Key.Delete)
        {
            model.DeleteCommand.Execute(null);
        }
        else if (e.Key == Key.F)
        {
            model.FrameCommand.Execute(null);
        }
        else if (e.Key == Key.Q)
        {
            model.SelectToolCommand.Execute(null);
        }
        else if (e.Key == Key.W)
        {
            model.MoveToolCommand.Execute(null);
        }
        else if (e.Key == Key.E)
        {
            model.RotateToolCommand.Execute(null);
        }
        else if (e.Key == Key.R)
        {
            model.ScaleToolCommand.Execute(null);
        }
        else
        {
            handled = false;
        }

        e.Handled = handled;
    }

    private void OpenContent(object? sender, TappedEventArgs e)
    {
        TreeView? tree = sender as TreeView;
        MainViewModel? model = Model;
        if (tree is null || model is null)
        {
            return;
        }

        ContentNode? node = tree.SelectedItem as ContentNode;
        if (node is not null)
        {
            model.OpenContent(node);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        MainViewModel? model = DataContext as MainViewModel;
        if (model is not null)
        {
            model.Dispose();
        }

        base.OnClosed(e);
    }

    private async void OpenProject(object? sender, RoutedEventArgs e)
    {
        FilePickerOpenOptions options = new FilePickerOpenOptions();
        options.Title = "Open a project";
        options.AllowMultiple = false;
        FilePickerFileType type = new FilePickerFileType("Straylight project");
        type.Patterns = new string[] { "*" + EditorProject.Extension };
        options.FileTypeFilter = new FilePickerFileType[] { type };
        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(options);
        if (files.Count == 0)
        {
            return;
        }

        string? path = files[0].TryGetLocalPath();
        MainViewModel? model = DataContext as MainViewModel;
        if (path is not null && model is not null)
        {
            model.Open(path);
        }
    }
}
