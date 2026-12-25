using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Tests.Inspector;

/// <summary>Scene rows for the inspector, including nonsequential plan identifiers and game-specific properties.</summary>
internal sealed class ComponentViewModelTestsBuilder : IDisposable
{
    public const string Hall = """
        { "id": "0000000000000007", "name": "Hall", "transform": {}, "building": {
          "wall": 0.3, "floor": 0.2, "weathering": 0.5, "storeys": [ { "name": "Gallery", "height": 7.5,
            "corners": [ { "id": 31, "x": 0, "z": 0, "note": "kept" }, { "id": 22, "x": 6, "z": 0 },
                         { "id": 9, "x": 6, "z": 4 }, { "id": 14, "x": 0, "z": 4 } ],
            "walls": [ { "id": 5, "from": 31, "to": 22, "outside": true }, { "id": 6, "from": 22, "to": 9, "outside": true },
                       { "id": 7, "from": 9, "to": 14, "outside": true }, { "id": 8, "from": 14, "to": 31, "outside": true } ],
            "openings": [ { "id": 11, "wall": 5, "along": 5, "width": 1, "height": 2.1, "anchor": "bottom" } ],
            "rooms": [ { "name": "Lobby", "x": 1, "z": 2 } ]
          } ] } }
        """;

    public const string Camera = """
        { "id": "000000000000000f", "name": "Fox" },
        { "id": "00000000000000c1", "name": "Camera", "transform": { "position": [0, 3, 6] },
          "camera": { "fieldOfView": 64, "extra": true }, "follow": { "target": "000000000000000f", "look": "target" } }
        """;

    public const string River = """
        { "id": "00000000000000d1", "name": "Brook", "transform": {}, "water": { "shape": "river",
          "points": [[0, 0, 0, 4, 0.8, 1], [0, 0, -12, 4, 0.8, 1], [4, -1, -20, 5, 1, 1]], "carve": true } },
        { "id": "00000000000000d2", "name": "Sea", "transform": {}, "water": { "shape": "sea" } },
        { "id": "00000000000000d3", "name": "Walker", "transform": {}, "wades": { "floatDepth": 1.3 } }
        """;

    public const string Keeper = """
        { "id": "00000000000000e1", "name": "Keeper", "transform": {}, "perceiver": { "sightRange": 12 }, "senses": { "calmSeconds": 0 } }
        """;

    public const string Marks = """
        { "id": "00000000000000f1", "name": "Poster", "transform": {}, "volume": { "shape": "box", "size": [1, 1.4, 0.2] }, "decal": { "opacity": 0.8 } },
        { "id": "00000000000000f2", "name": "Sign", "transform": {}, "screen": { "view": "Sign.slview", "size": [2.1, 1.35] } }
        """;

    private readonly EditorSceneTestsBuilder _scenes = new EditorSceneTestsBuilder();

    public EditorScene Scene
    {
        get { return _scenes.Scene; }
    }

    public SceneEntity Open(string rows, string name)
    {
        EditorScene scene = _scenes.Open("Scenes/Yard.slscene", rows);
        return scene.Find(name)!;
    }

    public ComponentViewModel Show(SceneEntity entity, string component)
    {
        return new ComponentViewModel(Scene, entity, component, FindNoFiles);
    }

    public void Dispose()
    {
        _scenes.Dispose();
    }

    private static IReadOnlyList<string> FindNoFiles(IReadOnlyList<string> extensions, string? dataType, string? kind)
    {
        return Array.Empty<string>();
    }
}
