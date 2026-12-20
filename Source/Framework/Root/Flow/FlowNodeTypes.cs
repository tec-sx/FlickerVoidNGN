using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Straylight.Framework.Flow;

/// <summary>
/// The kinds of node there are, by the name files give in <c>"type"</c>, with the names of their outputs. The root declares its own;
/// parts and kits declare theirs. Looked up while loading, never in a frame. Pattern: Registry.
/// </summary>
public sealed class FlowNodeTypes
{
    private static readonly string[] NoOutputs = Array.Empty<string>();

    private readonly Dictionary<string, Func<JsonElement, FlowNode>> _readers = new Dictionary<string, Func<JsonElement, FlowNode>>(StringComparer.Ordinal);
    private readonly Dictionary<string, string[]> _outputs = new Dictionary<string, string[]>(StringComparer.Ordinal);
    private readonly List<string> _names = new List<string>();
    private readonly Dictionary<string, string> _starts = new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly HashSet<string> _entities = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>How many kinds are declared; with <see cref="GetName"/>, for an editor's list of nodes.</summary>
    public int Count
    {
        get { return _names.Count; }
    }

    /// <param name="outputs">The outputs' names, by number, so links may name them; a node with one output needs none.</param>
    public void Register<T>(string name, JsonTypeInfo<T> json, string[]? outputs = null) where T : FlowNode
    {
        JsonReader<T> reader = new JsonReader<T>(json);
        Register(name, reader.Read, outputs);
    }

    public void Register(string name, Func<JsonElement, FlowNode> read, string[]? outputs = null)
    {
        if (!_readers.TryAdd(name, read))
        {
            throw new InvalidOperationException("The flow node '" + name + "' was declared twice.");
        }

        if (outputs is null)
        {
            outputs = NoOutputs;
        }

        _outputs.Add(name, outputs);
        _names.Add(name);
    }

    /// <summary>The JSON a new node of the kind starts from in tools, without its <c>type</c>: the fields to fill.</summary>
    public void SetStart(string type, string json)
    {
        _starts[type] = json;
    }

    /// <summary>Names a text field of the kind's nodes that names an entity by its id; tools pick the entity.</summary>
    public void SetEntity(string type, string key)
    {
        string name = type + "." + key;
        _entities.Add(name);
    }

    /// <summary>Whether the text field with the key of a node of the kind names an entity, as <see cref="SetEntity"/> named it.</summary>
    public bool NamesEntity(string type, string key)
    {
        string name = type + "." + key;
        return _entities.Contains(name);
    }

    /// <summary>The JSON a new node of the kind starts from, as <see cref="SetStart"/> named it; false for a kind that named none.</summary>
    public bool TryGetStart(string type, out string json)
    {
        string? found;
        if (_starts.TryGetValue(type, out found))
        {
            json = found;
            return true;
        }

        json = string.Empty;
        return false;
    }

    /// <summary>The kind declared at the place, in the order declared.</summary>
    public string GetName(int index)
    {
        return _names[index];
    }

    public bool Has(string type)
    {
        return _readers.ContainsKey(type);
    }

    /// <summary>The names of the kind's outputs, by number; empty for one with a single output or a kind nobody declared.</summary>
    public ReadOnlySpan<string> GetOutputs(string type)
    {
        string[]? outputs;
        if (!_outputs.TryGetValue(type, out outputs))
        {
            return ReadOnlySpan<string>.Empty;
        }

        return outputs;
    }

    /// <summary>A node as files write it; a kind nobody declared throws, naming it.</summary>
    public FlowNode Read(string type, JsonElement data)
    {
        Func<JsonElement, FlowNode>? read;
        if (!_readers.TryGetValue(type, out read))
        {
            throw new JsonException("No flow node is named '" + type + "'.");
        }

        return read(data);
    }

    /// <summary>The output's number, from a number or a name the kind declared; -1 when it has no such output.</summary>
    public int FindOutput(string type, string name)
    {
        string[]? outputs;
        if (!_outputs.TryGetValue(type, out outputs))
        {
            return -1;
        }

        return Array.IndexOf(outputs, name);
    }

    private sealed class JsonReader<T> where T : FlowNode
    {
        private readonly JsonTypeInfo<T> _json;

        public JsonReader(JsonTypeInfo<T> json)
        {
            _json = json;
        }

        public FlowNode Read(JsonElement data)
        {
            T? node = data.Deserialize(_json);
            if (node is null)
            {
                throw new JsonException("A flow node is an object.");
            }

            return node;
        }
    }
}
