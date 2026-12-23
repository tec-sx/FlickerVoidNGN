using System;
using System.Numerics;
using System.Text.Json;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Landscape;

/// <summary>A linear colour of a panel as a colour field edits it.</summary>
public sealed class LandscapeColor : IEditableValue
{
    private readonly Func<Vector3> _get;
    private readonly Action<Vector3> _set;

    public LandscapeColor(string label, Func<Vector3> get, Action<Vector3> set)
    {
        Label = label;
        _get = get;
        _set = set;
    }

    public string Label { get; }

    public Type Type
    {
        get { return typeof(Vector3); }
    }

    public bool CanWrite
    {
        get { return true; }
    }

    public bool AcceptsNull
    {
        get { return false; }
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
        Vector3 color = (Vector3)value!;
        _set(color);
    }

    public string ToJson(object? value)
    {
        Vector3 color = (Vector3)value!;
        return "[" + color.X + ", " + color.Y + ", " + color.Z + "]";
    }
}
