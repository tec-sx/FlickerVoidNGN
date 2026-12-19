using System;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

/// <summary>The viewport over a scene of a lamp and a mesh box, shown by the test game; skips the test on a machine with no GPU.</summary>
internal sealed class ViewportViewModelGreyboxTestsBuilder : IDisposable
{
    public const string Yard = "Scenes/Yard.slscene";

    public const string Lamp = "{ \"id\": \"0000000000000001\", \"name\": \"Lamp\", \"transform\": { \"position\": [3, 4, 3] }, \"pointLight\": { \"intensity\": 60, \"range\": 20 } }";

    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder();

    public ViewportViewModel Build()
    {
        return Build(Lamp);
    }

    public ViewportViewModel Build(string entities)
    {
        EditorScene scene = _scene.Open(Yard, entities);
        ViewportViewModel viewport = new ViewportViewModel(scene, false);
        scene.ShowChanges();
        return viewport;
    }

    public void Dispose()
    {
        _scene.Dispose();
    }
}
