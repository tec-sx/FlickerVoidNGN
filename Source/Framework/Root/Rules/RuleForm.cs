using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Rules;

/// <summary>
/// The fields a kind of condition or effect takes, each at what it is when left out, for tools that make and change rules. The kind's
/// own reading tells them (<see cref="RuleTypes.FindForm"/>), so none is declared twice.
/// </summary>
public sealed class RuleForm
{
    public readonly string Kind;

    /// <summary>Every field asked for, in the order asked.</summary>
    public readonly JsonObject Defaults = new JsonObject();

    private readonly HashSet<string> _tags = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, string[]> _words = new Dictionary<string, string[]>(StringComparer.Ordinal);
    private readonly Dictionary<string, double[]> _ranges = new Dictionary<string, double[]>(StringComparer.Ordinal);

    public RuleForm(string kind)
    {
        Kind = kind;
    }

    /// <summary>The form of a kind of rule of a module's own, found by reading one with none of its fields.</summary>
    public static RuleForm Of<T>(string kind, Func<FieldReader, T> read)
    {
        RuleForm form = new RuleForm(kind);
        form.Fill(read);
        return form;
    }

    /// <summary>Whether the field names a tag, or a definition by its tag.</summary>
    public bool NamesTag(string key)
    {
        return _tags.Contains(key);
    }

    /// <summary>The words the field takes; false for a free text.</summary>
    public bool TryGetWords(string key, out string[] words)
    {
        string[]? found;
        if (_words.TryGetValue(key, out found))
        {
            words = found;
            return true;
        }

        words = Array.Empty<string>();
        return false;
    }

    /// <summary>The lowest and highest the number field takes; false for a free number.</summary>
    public bool TryGetRange(string key, out double minimum, out double maximum)
    {
        double[]? found;
        if (_ranges.TryGetValue(key, out found))
        {
            minimum = found[0];
            maximum = found[1];
            return true;
        }

        minimum = double.NegativeInfinity;
        maximum = double.PositiveInfinity;
        return false;
    }

    /// <summary>Adds the fields the reading asks for; one asked for only after a needed one was missed is left out.</summary>
    internal void Fill<T>(Func<FieldReader, T> read)
    {
        using JsonDocument empty = JsonDocument.Parse("{}");
        FieldReader fields = FieldReader.ForForm(empty.RootElement, this);
        try
        {
            read(fields);
        }
        catch (Exception exception) when (RuleTypes.IsDataFault(exception))
        {
        }
    }

    internal void Add(string key, JsonNode value)
    {
        Defaults[key] = value;
    }

    internal void AddTag(string key)
    {
        Defaults[key] = string.Empty;
        _tags.Add(key);
    }

    internal void AddWords(string key, string[] words, int fallback)
    {
        string word = string.Empty;
        if (fallback >= 0 && fallback < words.Length)
        {
            word = words[fallback];
        }

        Defaults[key] = word;
        _words[key] = words;
    }

    internal void AddNumber(string key, double value, double least, double most)
    {
        Defaults[key] = value;
        if (!double.IsInfinity(least) || !double.IsInfinity(most))
        {
            _ranges[key] = new double[] { least, most };
        }
    }
}
