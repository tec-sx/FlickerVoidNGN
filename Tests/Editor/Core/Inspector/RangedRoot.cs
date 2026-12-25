using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Tests.Inspector;

/// <summary>A row held in memory whose kind names the ranges of some of its numbers, and which of them are whole.</summary>
internal sealed class RangedRoot : IJsonRoot
{
    private readonly Dictionary<string, double[]> _ranges = new Dictionary<string, double[]>();
    private readonly HashSet<string> _whole = new HashSet<string>();
    private JsonNode? _held;

    public RangedRoot(string json)
    {
        _held = JsonNode.Parse(json);
    }

    /// <summary>How often it was written.</summary>
    public int Writes { get; private set; }

    public RuleTypes? Rules
    {
        get { return null; }
    }

    public EditorScene? Scene
    {
        get { return null; }
    }

    public RangedRoot WithRange(string key, double minimum, double maximum)
    {
        _ranges[key] = new double[] { minimum, maximum };
        return this;
    }

    public RangedRoot WithWhole(string key)
    {
        _whole.Add(key);
        return this;
    }

    public JsonNode? Read()
    {
        return _held;
    }

    public void Write(JsonNode? value)
    {
        Writes++;
        _held = value;
    }

    public bool TryGetChoices(string key, out string[] words)
    {
        words = Array.Empty<string>();
        return false;
    }

    public bool TryGetFiles(string key, out string[] extensions)
    {
        extensions = Array.Empty<string>();
        return false;
    }

    public bool NamesEntity(string? rule, string key)
    {
        return false;
    }

    public bool NamesTag(string key)
    {
        return false;
    }

    public bool TryGetRange(string key, out double minimum, out double maximum)
    {
        double[]? range;
        bool found = _ranges.TryGetValue(key, out range);
        minimum = found ? range![0] : double.NegativeInfinity;
        maximum = found ? range![1] : double.PositiveInfinity;
        return found;
    }

    public bool IsWhole(string key)
    {
        return _whole.Contains(key);
    }
}
