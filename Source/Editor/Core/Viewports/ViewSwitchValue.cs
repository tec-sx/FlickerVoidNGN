using System.Text.Json;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Viewports;

/// <summary>One of the editor view's switches as a field: the sky, local lights, probes, ray tracing or depth fades.</summary>
public sealed class ViewSwitchValue : IEditableValue
{
    private readonly EditorView _view;
    private readonly ViewSwitchType _switch;
    private readonly Action _edited;

    public ViewSwitchValue(EditorView view, ViewSwitchType type, Action edited)
    {
        _view = view;
        _switch = type;
        _edited = edited;
        Label = DisplayNames.FromIdentifier(type.ToString());
    }

    public string Label { get; }

    public Type Type
    {
        get { return typeof(bool); }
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
        return _view.GetSwitch(_switch);
    }

    public void Set(object? value)
    {
        bool on = value is true;
        _view.SetSwitch(_switch, on);
        _edited();
    }

    public string ToJson(object? value)
    {
        if (value is true)
        {
            return "true";
        }

        return "false";
    }
}
