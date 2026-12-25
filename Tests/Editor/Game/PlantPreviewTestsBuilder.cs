using System;
using System.Collections.Generic;

using Straylight.Editor.Game;

namespace Straylight.Editor.Tests.Game;

/// <summary>Pictures of plants drawn by the test game, as many at once as a test asks for.</summary>
internal sealed class PlantPreviewTestsBuilder : IDisposable
{
    private readonly MainWindowViewModelTestsBuilder _main = new MainWindowViewModelTestsBuilder();
    private readonly List<PlantPreview> _previews = new List<PlantPreview>();

    public PlantPreview Build()
    {
        PlantPreview preview = new PlantPreview(_main.ViewModel.Viewport.Scene);
        _previews.Add(preview);
        return preview;
    }

    public void Dispose()
    {
        foreach (PlantPreview preview in _previews)
        {
            preview.Dispose();
        }

        _main.Dispose();
    }
}
