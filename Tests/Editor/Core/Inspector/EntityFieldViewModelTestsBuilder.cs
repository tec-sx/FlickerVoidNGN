using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Tests.Inspector;

/// <summary>A yard with a fox and a camera that follows, shown by the test game, and the camera's follow in the inspector.</summary>
internal sealed class EntityFieldViewModelTestsBuilder : IDisposable
{
    public const string FoxId = "000000000000000f";

    private const string Fox = "{ \"id\": \"000000000000000f\", \"name\": \"Fox\" }";

    private const string Camera = "{ \"id\": \"00000000000000c1\", \"name\": \"Camera\", \"transform\": { \"position\": [0, 3, 6] }, \"camera\": {} }";

    private readonly EditorSceneTestsBuilder _scenes = new EditorSceneTestsBuilder();

    public EditorScene Open()
    {
        string entities = Fox + ", " + Camera;
        return _scenes.Open("Scenes/Yard.slscene", entities);
    }

    /// <summary>The fields of the camera's follow, as the inspector shows them.</summary>
    public IReadOnlyList<FieldViewModel> ShowFollow(EditorScene scene, Entity camera)
    {
        ComponentViewModel shown = new ComponentViewModel(scene, camera, "follow", FindNoFiles);
        return shown.Fields;
    }

    public static EntityFieldViewModel FindTarget(IReadOnlyList<FieldViewModel> fields)
    {
        for (int index = 0; index < fields.Count; index++)
        {
            EntityFieldViewModel? entity = fields[index] as EntityFieldViewModel;
            if (entity is not null && entity.Label == "Target")
            {
                return entity;
            }
        }

        throw new InvalidOperationException("The follow shows no Target field naming an entity.");
    }

    public static string ReadTarget(EditorScene scene, Entity camera)
    {
        System.Text.Json.Nodes.JsonNode? follow = scene.GetComponent(camera, "follow");
        if (follow is null)
        {
            return "";
        }

        System.Text.Json.Nodes.JsonNode? target = follow["target"];
        if (target is null)
        {
            return "";
        }

        return target.GetValue<string>();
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
