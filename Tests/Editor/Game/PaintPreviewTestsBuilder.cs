using System;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Editor.Tests;

namespace Straylight.Editor.Tests.Game;

/// <summary>Pictures of paint drawn by the test game, of materials it is shown: flat colours that tell wherever they lie.</summary>
internal sealed class PaintPreviewTestsBuilder : IDisposable
{
    public const string Red = "Materials/Red.slmat";
    public const string Shade = "Materials/Shade.slmat";
    public const string Blue = "Materials/Blue.slmat";
    public const string Broken = "Materials/Broken.slmat";

    private readonly MainWindowViewModelTestsBuilder _main = new MainWindowViewModelTestsBuilder();
    private PaintPreview? _preview;

    public PaintPreviewTestsBuilder()
    {
        Write(Red, "\"tint\": [0.9, 0.02, 0.02]");
        Write(Blue, "\"tint\": [0.02, 0.02, 0.9]");
        Write(Shade, "\"tint\": [0.1, 0.1, 0.1], \"stain\": 1");
        Scene.ShowFile(Broken, "{ \"parameters\": ");
    }

    public EditorScene Scene
    {
        get { return _main.ViewModel.Viewport.Scene; }
    }

    public PaintPreview Build()
    {
        _preview = new PaintPreview(Scene);
        return _preview;
    }

    public void Dispose()
    {
        _preview?.Dispose();
        _main.Dispose();
    }

    private void Write(string path, string parameters)
    {
        string text = "{ \"parent\": \"Engine/Rendering/Masters/Painted.slmaster\", \"parameters\": { " + parameters + " } }";
        Scene.ShowFile(path, text);
    }
}
