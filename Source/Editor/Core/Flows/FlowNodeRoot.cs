using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Scenes;

namespace Straylight.Editor.Core.Flows;

/// <summary>A flow node's object as the root of its fields: a write copies the new values into the node in place and tells the graph.</summary>
public sealed class FlowNodeRoot : IJsonRoot
{
    private readonly JsonObject _node;
    private readonly Action _edited;
    private readonly EditorScene? _scene;

    /// <param name="scene">The scene open beside the flow, whose entities a field naming one picks from; null for none.</param>
    public FlowNodeRoot(JsonObject node, Action edited, EditorScene? scene)
    {
        _node = node;
        _edited = edited;
        _scene = scene;
    }

    public EditorScene? Scene
    {
        get { return _scene; }
    }

    /// <summary>Whether the game's kind of node names the field an entity, or the kind of rule it sits in does.</summary>
    public bool NamesEntity(string? rule, string key)
    {
        if (_scene is null)
        {
            return false;
        }

        Straylight.Framework.Game game = _scene.View.Game;
        if (rule is not null)
        {
            return game.Rules.NamesEntity(rule, key);
        }

        JsonValue? type = _node["type"] as JsonValue;
        string? text;
        if (type is null || !type.TryGetValue(out text) || text is null)
        {
            return false;
        }

        return game.Flow.Nodes.NamesEntity(text, key);
    }

    /// <summary>Flow nodes name no tags yet.</summary>
    public bool NamesTag(string key)
    {
        return false;
    }

    public Straylight.Framework.Rules.RuleTypes? Rules
    {
        get { return _scene?.View.Game.Rules; }
    }

    public JsonNode? Read()
    {
        return _node;
    }

    /// <summary>Flow nodes name no choices yet.</summary>
    public bool TryGetChoices(string key, out string[] words)
    {
        words = Array.Empty<string>();
        return false;
    }

    /// <summary>Flow nodes name no ranges yet.</summary>
    public bool TryGetRange(string key, out double minimum, out double maximum)
    {
        minimum = double.NegativeInfinity;
        maximum = double.PositiveInfinity;
        return false;
    }

    /// <summary>Flow nodes name no file types yet.</summary>
    public bool TryGetFiles(string key, out string[] extensions)
    {
        extensions = Array.Empty<string>();
        return false;
    }

    public void Write(JsonNode? value)
    {
        JsonObject? written = value as JsonObject;
        if (written is null)
        {
            return;
        }

        List<string> keys = new List<string>();
        foreach (KeyValuePair<string, JsonNode?> property in written)
        {
            keys.Add(property.Key);
        }

        foreach (string key in keys)
        {
            JsonNode? child = written[key];
            written.Remove(key);
            _node[key] = child;
        }

        _edited();
    }
}
