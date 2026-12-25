using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Landscape;

/// <summary>
/// The Landscape mode's tools in groups, added by the systems whose things they shape: the ground's sculpting, painting and shapes,
/// water, plants. Pattern: Registry.
/// </summary>
public sealed class LandscapeTools
{
    /// <summary>The section of the key bindings the tools' keys are in.</summary>
    public const string Section = "Landscape";

    public const string Smaller = Section + ".Smaller";
    public const string Larger = Section + ".Larger";
    public const string DragSize = Section + ".DragSize";
    public const string DragStrength = Section + ".DragStrength";

    private readonly KeyBindings _bindings;
    private readonly List<LandscapeGroup> _groups = new List<LandscapeGroup>();

    public LandscapeTools(KeyBindings bindings)
    {
        _bindings = bindings;
    }

    /// <summary>The groups in the rail's order.</summary>
    public IReadOnlyList<LandscapeGroup> Groups
    {
        get { return _groups; }
    }

    /// <summary>
    /// Adds a group: a button in the rail and its tools, at least one, in the strip over the view, each with its key in the section
    /// Landscape. The groups stand by their order: Sculpt 10, Paint 20, Shape 30, Water 40, Foliage 50. Without an icon the button has
    /// its first tool's.
    /// </summary>
    public void AddGroup(string name, int order, ReadOnlySpan<LandscapeTool> tools, string? icon = null)
    {
        if (tools.Length == 0)
        {
            throw new ArgumentException("The group " + name + " has no tools.", nameof(tools));
        }

        if (_groups.Count == 0)
        {
            _bindings.Add(Section, "Smaller", "Brush smaller", new KeyChord(ViewportKey.BracketLeft));
            _bindings.Add(Section, "Larger", "Brush larger", new KeyChord(ViewportKey.BracketRight));
            _bindings.Add(Section, "DragSize", "Drag the brush's size", new KeyChord(ViewportKey.F));
            _bindings.Add(Section, "DragStrength", "Drag the brush's strength", new KeyChord(ViewportKey.F, ChordModifiers.Shift));
        }

        LandscapeTool[] own = tools.ToArray();
        for (int i = 0; i < own.Length; i++)
        {
            _bindings.Add(Section, own[i].Id, own[i].Name, own[i].DefaultKey);
        }

        string shown = own[0].Icon;
        if (icon is not null)
        {
            shown = icon;
        }

        LandscapeGroup group = new LandscapeGroup(name, shown, order, own);
        int place = 0;
        while (place < _groups.Count && _groups[place].Order <= order)
        {
            place++;
        }

        _groups.Insert(place, group);
    }

    /// <summary>The key that takes the tool, as tooltips show it; null for none.</summary>
    public string? FindGesture(LandscapeTool tool)
    {
        KeyBinding? binding = _bindings.Get(Section + "." + tool.Id);
        if (binding is null)
        {
            return null;
        }

        return binding.Gesture;
    }

    /// <summary>The tool the key takes, or null.</summary>
    public LandscapeTool? Find(ViewportKey key, ChordModifiers modifiers)
    {
        for (int i = 0; i < _groups.Count; i++)
        {
            IReadOnlyList<LandscapeTool> tools = _groups[i].Tools;
            for (int j = 0; j < tools.Count; j++)
            {
                if (_bindings.Is(Section + "." + tools[j].Id, key, modifiers))
                {
                    return tools[j];
                }
            }
        }

        return null;
    }

    /// <summary>The tool that edits the entity, or null.</summary>
    public LandscapeTool? FindTool(SceneEntity entity)
    {
        for (int i = 0; i < _groups.Count; i++)
        {
            for (int j = 0; j < _groups[i].Tools.Count; j++)
            {
                if (_groups[i].Tools[j].Edits(entity))
                {
                    return _groups[i].Tools[j];
                }
            }
        }

        return null;
    }

    public LandscapeGroup? FindGroup(LandscapeTool? tool)
    {
        for (int i = 0; i < _groups.Count; i++)
        {
            for (int j = 0; j < _groups[i].Tools.Count; j++)
            {
                if (_groups[i].Tools[j] == tool)
                {
                    return _groups[i];
                }
            }
        }

        return null;
    }
}
