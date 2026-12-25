using Avalonia.Controls;

using Straylight.Editor.Game;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

/// <summary>A narrow Parts outliner on a building with two rooms, four walls, a doorway and a pillar.</summary>
internal sealed class ArchitectPartsViewTestsBuilder : IDisposable
{
    private const string Hall = """
        { "id": "0000000000000007", "name": "Hall", "transform": {}, "building": {
          "wall": 0.3, "floor": 0.2, "storeys": [ { "height": 3,
            "corners": [ { "id": 1, "x": 0, "z": 0 }, { "id": 2, "x": 6, "z": 0 },
                         { "id": 3, "x": 6, "z": 4 }, { "id": 4, "x": 0, "z": 4 } ],
            "walls": [ { "id": 5, "from": 1, "to": 2, "outside": true }, { "id": 6, "from": 2, "to": 3, "outside": true },
                       { "id": 7, "from": 3, "to": 4, "outside": true }, { "id": 8, "from": 4, "to": 1, "outside": true } ],
            "openings": [ { "id": 11, "wall": 6, "along": 2, "width": 1, "height": 2.1, "anchor": "bottom" } ],
            "rooms": [ { "name": "Lobby", "x": 1, "z": 2 }, { "name": "Room 4", "x": 4, "z": 2 } ],
            "pillars": [ { "id": 19, "x": 3, "z": 2, "size": 0.4 } ]
          } ] } }
        """;

    private readonly ViewportViewModelGreyboxTestsBuilder _builder = new ViewportViewModelGreyboxTestsBuilder();

    public Window Build()
    {
        ViewportViewModel viewport = _builder.Build(Hall);
        SceneEntity hall = viewport.Scene.Find("Hall")!;
        viewport.EnterArchitect(hall).Should().BeTrue();
        Window window = new Window();
        window.Width = 230;
        window.Height = 380;
        window.DataContext = viewport;
        ArchitectPartsView view = new ArchitectPartsView();
        view.DataContext = viewport.ArchitectTools;
        window.Content = view;
        window.Show();
        return window;
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
