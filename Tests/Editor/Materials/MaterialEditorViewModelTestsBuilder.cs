using System;
using System.IO;

using Avalonia.Controls;
using Avalonia.Threading;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Materials;
using Straylight.Editor.Assets.Tests.Materials;
using Straylight.Editor.Materials;
using Straylight.Engine.Managers.Graphics.Materials;

namespace Straylight.Editor.Tests.Materials;

/// <summary>
/// Builds the material editor over a temporary content folder, with a substitute preview; its built content holds only the scene
/// shader's parameters, copied from the tests' own built content, unless the engine's masters are asked for.
/// </summary>
internal sealed class MaterialEditorViewModelTestsBuilder : IDisposable
{
    private readonly MaterialBrowserTestsBuilder _files = new MaterialBrowserTestsBuilder();
    private readonly string _built;

    public MaterialEditorViewModelTestsBuilder()
    {
        string folderName = Path.GetRandomFileName();
        _built = Path.Combine(Path.GetTempPath(), folderName);
        string source = Path.Combine(AppContext.BaseDirectory, "Content", MaterialLibrary.SceneParametersPath);
        string target = Path.Combine(_built, MaterialLibrary.SceneParametersPath);
        string folder = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(folder);
        File.Copy(source, target);
    }

    public IMaterialPreview Preview { get; } = Substitute.For<IMaterialPreview>();

    public UnsavedContent Content { get; private set; } = null!;

    public string Folder
    {
        get { return _files.Folder; }
    }

    public MaterialEditorViewModelTestsBuilder WithMaterial(string path, string text)
    {
        _files.WithFile(path, text);
        return this;
    }

    /// <summary>A file of the engine's in the built content, such as one of its masters.</summary>
    public MaterialEditorViewModelTestsBuilder WithBuilt(string path, string text)
    {
        string fullPath = Path.Combine(_built, path);
        string folder = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(folder);
        File.WriteAllText(fullPath, text);
        return this;
    }

    public MaterialEditorViewModel Build()
    {
        Content = new UnsavedContent(new ContentManager(_files.Folder));
        byte[] pixels = new byte[4];
        Preview.Render(Arg.Any<MaterialFile>(), Arg.Any<PreviewView>(), Arg.Any<int>()).Returns(pixels);
        return new MaterialEditorViewModel(Content, Preview, _built);
    }

    public string ReadMaterial(string path)
    {
        string fullPath = Path.Combine(_files.Folder, path);
        return File.ReadAllText(fullPath);
    }

    public Window Show(MaterialEditorViewModel editor)
    {
        MaterialEditorView view = new MaterialEditorView();
        view.DataContext = editor;
        Window window = new Window();
        window.Width = 1200;
        window.Height = 900;
        window.Content = view;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    public void Dispose()
    {
        _files.Dispose();
        Directory.Delete(_built, true);
    }
}
