using System;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets;
using Straylight.Editor.Plants;

namespace Straylight.Editor.Tests.Plants;

/// <summary>The New Plant creator over one plant's file of a project in a temporary folder, drawn by the test game.</summary>
internal sealed class PlantEditorViewModelTestsBuilder : IDisposable
{
    public const string Path = "Foliage/Plant.slfoliage";

    private readonly MainWindowViewModelTestsBuilder _main = new MainWindowViewModelTestsBuilder();
    private PlantEditorViewModel? _editor;

    public UnsavedContent Content
    {
        get { return _main.Content; }
    }

    public PlantEditorViewModelTestsBuilder WithFile(string path, string text)
    {
        _main.WithFile(path, text);
        return this;
    }

    public PlantEditorViewModel Build(string text)
    {
        _main.WithFile(Path, text);
        MainWindowViewModel main = _main.ViewModel;
        _editor = new PlantEditorViewModel(_main.Content, main.Viewport.Scene, Path);
        return _editor;
    }

    public JsonObject ReadFile()
    {
        return (JsonObject)JsonNode.Parse(Content.Read(Path))!;
    }

    public void Dispose()
    {
        _editor?.Dispose();
        _main.Dispose();
    }
}
