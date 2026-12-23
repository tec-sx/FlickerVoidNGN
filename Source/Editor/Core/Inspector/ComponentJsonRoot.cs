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

    /// <summary>The words the game's kind names for the field (<see cref="Straylight.Framework.Entities.ComponentKind.SetChoices"/>).</summary>
    public bool TryGetChoices(string key, out string[] words)
    {
        Straylight.Framework.Entities.ComponentKind? kind = _scene.View.Game.Components.Find(_kind);
        if (kind is null)
        {
            words = Array.Empty<string>();
            return false;
        }

        return kind.TryGetChoices(key, out words);
    }

    /// <summary>Whether the game's kind names the field an entity (<see cref="Straylight.Framework.Entities.ComponentKind.SetEntity"/>), or the rule's kind does.</summary>
    public bool NamesEntity(string? rule, string key)
    {
        if (rule is not null)
        {
            return _scene.View.Game.Rules.NamesEntity(rule, key);
        }

        Straylight.Framework.Entities.ComponentKind? kind = _scene.View.Game.Components.Find(_kind);
        if (kind is null)
        {
            return false;
        }

        return kind.NamesEntity(key);
    }

    /// <summary>Whether the game's kind names the field a tag (<see cref="Straylight.Framework.Entities.ComponentKind.SetTag"/>), or the rule's kind does.</summary>
    public bool NamesTag(string? rule, string key)
    {
        if (rule is not null)
        {
            return _scene.View.Game.Rules.NamesTag(rule, key);
        }

        Straylight.Framework.Entities.ComponentKind? kind = _scene.View.Game.Components.Find(_kind);
        return kind is not null && kind.NamesTag(key);
    }

    public EditorScene? Scene
    {
        get { return _scene; }
    }

    /// <summary>The file types the game's kind names for the field (<see cref="Straylight.Framework.Entities.ComponentKind.SetFiles"/>).</summary>
    public bool TryGetFiles(string key, out string[] extensions)
    {
        Straylight.Framework.Entities.ComponentKind? kind = _scene.View.Game.Components.Find(_kind);
        if (kind is null)
        {
            extensions = Array.Empty<string>();
            return false;
        }

        return kind.TryGetFiles(key, out extensions);
    }

    /// <summary>The range the game's kind names for the field (<see cref="Straylight.Framework.Entities.ComponentKind.SetRange"/>).</summary>
    public bool TryGetRange(string key, out double minimum, out double maximum)
    {
        Straylight.Framework.Entities.ComponentKind? kind = _scene.View.Game.Components.Find(_kind);
        if (kind is null)
        {
            minimum = double.NegativeInfinity;
            maximum = double.PositiveInfinity;
            return false;
        }

        return kind.TryGetRange(key, out minimum, out maximum);
    }
}
