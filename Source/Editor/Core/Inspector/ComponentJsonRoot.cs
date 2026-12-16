using System.Text.Json.Nodes;

using Straylight.Editor.Core.Scenes;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Inspector;

/// <summary>A component of an entity in the edited scene, written through the scene so each change can be undone.</summary>
public sealed class ComponentJsonRoot : IJsonRoot
{
    private readonly EditorScene _scene;
    private readonly Entity _entity;
    private readonly string _kind;

    public ComponentJsonRoot(EditorScene scene, Entity entity, string kind)
    {
        _scene = scene;
        _entity = entity;
        _kind = kind;
    }

    public JsonNode? Read()
    {
        return _scene.GetComponent(_entity, _kind);
    }

    public void Write(JsonNode? value)
    {
        _scene.SetComponent(_entity, _kind, value);
    }
}
