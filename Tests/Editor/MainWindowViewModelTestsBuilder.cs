using System;
using System.IO;

using NSubstitute;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Projects;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;
using Straylight.Editor.Persistence.Layout;
using Straylight.Editor.Persistence.Projects;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests;

/// <summary>
/// The editor's main window over a project in a temporary folder, its scene shown by the test game, with a mood file
/// (<see cref="Night"/>) and a scene (<see cref="Room"/>) in its content. Skips the test on a machine with no GPU.
/// </summary>
internal sealed class MainWindowViewModelTestsBuilder : IDisposable
{
    public const string Night = "Moods/Night.slmood";
    public const string Room = "Scenes/Room.slscene";
    public const string Hall = "Scenes/Hall.slscene";

    private const string Lamp = "{ \"id\": \"0000000000000001\", \"name\": \"Lamp\", \"components\": { \"transform\": {} } }";

    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder();
    private UnsavedContent? _content;
    private MainWindowViewModel? _viewModel;

    public IGameLauncher Launcher { get; } = Substitute.For<IGameLauncher>();

    public EditorLayout? Layout { get; private set; }

    public MainWindowViewModelTestsBuilder WithLayout()
    {
        string path = Path.Combine(_scene.ContentFolder, "Layout.json");
        Layout = new EditorLayout(path);
        return this;
    }

    /// <summary>Shows the project by another game than the tests' own.</summary>
    public MainWindowViewModelTestsBuilder WithGame(GameCode code)
    {
        _scene.WithGame(code);
        return this;
    }

    public MenuChoice Choice(string name)
    {
        foreach (MenuChoice choice in ViewModel.PaletteChoices)
        {
            if (choice.Name == name)
            {
                return choice;
            }
        }

        throw new InvalidOperationException("No palette entry: " + name);
    }

    public MainWindowViewModelTestsBuilder()
    {
        WriteFile(Night, "{ \"exposure\": 0.5 }");
        WriteFile(Hall, "{ \"entities\": [ " + Lamp + " ] }");
    }

    public MainWindowViewModel ViewModel
    {
        get
        {
            if (_viewModel is null)
            {
                _viewModel = Build();
            }

            return _viewModel;
        }
    }

    /// <summary>The editor's content, unsaved edits over the folder.</summary>
    public UnsavedContent Content
    {
        get { return _content!; }
    }

    public MainWindowViewModelTestsBuilder WithFile(string path, string text)
    {
        WriteFile(path, text);
        return this;
    }

    /// <summary>Opens the file as a double-click in the content drawer does.</summary>
    public void OpenInBrowser(string path, AssetType type)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        AssetEntry entry = new AssetEntry(path, name, type);
        ViewModel.Assets.Open(entry);
    }

    /// <summary>The View tab's field of the label, of the mood it shows now.</summary>
    public T Field<T>(string label)
        where T : FieldViewModel
    {
        foreach (FieldViewModel field in ViewModel.ViewSettings.Fields)
        {
            if (field.Label == label)
            {
                return (T)field;
            }
        }

        throw new InvalidOperationException("The View tab has no field " + label + ".");
    }

    /// <summary>Draws one frame of the viewport, so the game builds its mood.</summary>
    public void Render()
    {
        ViewportViewModel viewport = ViewModel.Viewport;
        byte[] pixels = new byte[viewport.Scene.View.Width * viewport.Scene.View.Height * 4];
        viewport.Scene.View.Render(viewport.Camera, pixels);
    }

    /// <summary>The exposure the game's mood has after a frame.</summary>
    public float RenderedExposure()
    {
        Render();
        return ViewModel.Viewport.Scene.Game.Direction!.Mood.Current.Exposure;
    }

    public void Dispose()
    {
        _scene.Dispose();
    }

    private MainWindowViewModel Build()
    {
        EditorScene scene = _scene.Open(Room, Lamp);
        ContentManager disk = new ContentManager(_scene.ContentFolder);
        _content = new UnsavedContent(disk);
        ViewportViewModel viewport = new ViewportViewModel(scene, false);
        ContentFileFinder files = new ContentFileFinder(_content);
        InspectorViewModel inspector = new InspectorViewModel(scene, files.Find);
        return new MainWindowViewModel(viewport, inspector, _content, null, null, null, Layout, Launcher);
    }

    private void WriteFile(string path, string text)
    {
        string fullPath = Path.Combine(_scene.ContentFolder, path);
        string folder = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(folder);
        File.WriteAllText(fullPath, text);
    }
}
