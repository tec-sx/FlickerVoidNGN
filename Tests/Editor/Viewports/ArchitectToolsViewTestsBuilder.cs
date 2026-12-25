using Avalonia.Controls;

using Straylight.Editor.Core.Undo;
using Straylight.Editor.Game;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

/// <summary>An Architect inspector with a 4.8 m wall and an asymmetric doorway on the next wall.</summary>
internal sealed class ArchitectToolsViewTestsBuilder : IDisposable
{
    private const string Hall = """
        { "id": "0000000000000007", "name": "Hall", "transform": {}, "building": {
          "wall": 0.3, "floor": 0.2, "storeys": [ { "height": 3,
            "corners": [ { "id": 1, "x": 0, "z": 0 }, { "id": 2, "x": 4.8, "z": 0 },
                         { "id": 3, "x": 4.8, "z": 4 }, { "id": 4, "x": 0, "z": 4 } ],
            "walls": [ { "id": 5, "from": 1, "to": 2, "outside": true }, { "id": 6, "from": 2, "to": 3, "outside": true },
                       { "id": 7, "from": 3, "to": 4, "outside": true }, { "id": 8, "from": 4, "to": 1, "outside": true } ],
            "openings": [ { "id": 11, "wall": 6, "along": 2, "width": 1.45, "height": 2.3, "anchor": "bottom",
                            "corners": [0.25, 0.5, 0.75, 0] } ]
          } ] } }
        """;

    private readonly ViewportViewModelGreyboxTestsBuilder _builder = new ViewportViewModelGreyboxTestsBuilder();
    private UndoHistory? _history;

    public ViewportViewModel Build()
    {
        ViewportViewModel viewport = _builder.Build(Hall);
        SceneEntity hall = viewport.Scene.Find("Hall")!;
        viewport.EnterArchitect(hall).Should().BeTrue();
        _history = viewport.Scene.History;
        return viewport;
    }

    public Window Show(ArchitectToolsViewModel tools)
    {
        Window window = new Window();
        window.Width = 420;
        window.Height = 850;
        ArchitectToolsView view = new ArchitectToolsView();
        view.DataContext = tools;
        window.Content = view;
        UndoShortcuts.Attach(window, FindHistory);
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private UndoHistory? FindHistory()
    {
        return _history;
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
