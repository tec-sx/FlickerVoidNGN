using System;
using System.Text.Json;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Landscape;

/// <summary>One tag of a panel by its name, empty for none, as a tag field picks it.</summary>
public sealed class LandscapeTag : IEditableValue
{
    private readonly Func<string> _get;
    private readonly Action<string> _set;

    public LandscapeTag(string label, Func<string> get, Action<string> set)
    {
        Label = label;
        _get = get;
        _set = set;
    }

    public string Label { get; }

    public Type Type
    {
        get { return typeof(string); }
    }

    public bool CanWrite
    {
        get { return true; }
    }

    public bool AcceptsNull
    {
        get { return true; }
    }

    public JsonSerializerOptions? Options
    {
        get { return null; }
    }

    public TAttribute? GetAttribute<TAttribute>()
        where TAttribute : Attribute
    {
        return null;
    }

    public object? Get()
    {
        return _get();
    }

    public void Set(object? value)
    {
        string? name = value as string;
        if (name is null)
        {
            name = string.Empty;
        }

        _set(name);
    }

    public string ToJson(object? value)
    {
        return "\"" + (string?)value + "\"";
    }
}
