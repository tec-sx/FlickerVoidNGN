using System;
using System.Globalization;
using System.Numerics;
using System.Text.Json;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Environments;

/// <summary>A world light value at the Day dock's hour as a field: a number, or a colour picked as one.</summary>
public sealed class MoodFieldValue : IEditableValue
{
    private static readonly ColorAttribute ColorLook = new ColorAttribute();

    private readonly MoodValueInfo _info;
    private readonly MoodValueSet _values;
    private readonly Action _edited;

    public MoodFieldValue(MoodValueInfo info, MoodValueSet values, Action edited)
    {
        _info = info;
        _values = values;
        _edited = edited;
        Label = DisplayNames.FromIdentifier(info.Name);
    }

    public string Label { get; }

    public Type Type
    {
        get
        {
            if (_info.IsColor)
            {
                return typeof(Vector3);
            }

            return typeof(float);
        }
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
        if (_info.IsColor)
        {
            return ColorLook as TAttribute;
        }

        Attribute? found = Straylight.Editor.Core.Viewports.MoodValueProperty.FindAttribute(_info.Value);
        return found as TAttribute;
    }

    public object? Get()
    {
        if (_info.IsColor)
        {
            return _values.GetColor(_info);
        }

        return _values.GetNumber(_info);
    }

    public void Set(object? value)
    {
        if (_info.IsColor && value is Vector3)
        {
            _values.SetColor(_info, (Vector3)value);
        }
        else if (!_info.IsColor && value is float)
        {
            _values.SetNumber(_info, (float)value);
        }
        else
        {
            return;
        }

        _edited();
    }

    public string ToJson(object? value)
    {
        if (value is Vector3)
        {
            Vector3 color = (Vector3)value;
            return "[" + Write(color.X) + ", " + Write(color.Y) + ", " + Write(color.Z) + "]";
        }

        if (value is float)
        {
            return Write((float)value);
        }

        return "null";
    }

    private static string Write(float value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }
}
