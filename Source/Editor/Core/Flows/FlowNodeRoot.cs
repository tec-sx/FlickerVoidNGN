using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Flows;

/// <summary>A flow node's object as the root of its fields: a write copies the new values into the node in place and tells the graph.</summary>
public sealed class FlowNodeRoot : IJsonRoot
{
    private readonly JsonObject _node;
    private readonly Action _edited;

    public FlowNodeRoot(JsonObject node, Action edited)
    {
        _node = node;
        _edited = edited;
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
