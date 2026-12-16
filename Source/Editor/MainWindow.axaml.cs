using System;
using System.Collections.Generic;

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;

using Straylight.Editor.Projects;
using Straylight.Editor.Shell;

namespace Straylight.Editor;

/// <summary>The editor's window: the bar, the scene's outline, the viewport and the inspector.</summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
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
