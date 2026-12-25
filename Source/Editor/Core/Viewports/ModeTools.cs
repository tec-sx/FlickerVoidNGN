using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Viewports;

/// <summary>The tools of one mode in groups, added by the systems whose things they shape. Pattern: Registry.</summary>
public sealed class ModeTools
{
    /// <summary>The section of the key bindings the tools' keys are in.</summary>
    public readonly string Section;

    private readonly KeyBindings _bindings;
    private readonly List<ModeToolGroup> _groups = new List<ModeToolGroup>();

    public ModeTools(KeyBindings bindings, string section)
    {
        _bindings = bindings;
        Section = section;
    }

    /// <summary>The groups in the rail's order.</summary>
    public IReadOnlyList<ModeToolGroup> Groups
    {
        get { return _groups; }
    }

    /// <summary>
    /// Adds a group: a button in the rail and its tools, at least one, in the strip over the view, each with its key in the mode's
    /// section. The groups stand by their order. Without an icon the button has its first tool's.
    /// </summary>
    public void AddGroup(string name, int order, ReadOnlySpan<ModeTool> tools, string? icon = null)
    {
        if (tools.Length == 0)
        {
            throw new ArgumentException("The group " + name + " has no tools.", nameof(tools));
        }

        ModeTool[] own = tools.ToArray();
        for (int i = 0; i < own.Length; i++)
        {
            _bindings.Add(Section, own[i].Id, own[i].Name, own[i].DefaultKey);
        }

        string shown = own[0].Icon;
        if (icon is not null)
        {
            shown = icon;
        }

        ModeToolGroup group = new ModeToolGroup(name, shown, order, own);
        int place = 0;
        while (place < _groups.Count && _groups[place].Order <= order)
        {
            place++;
        }

        _groups.Insert(place, group);
    }

    /// <summary>The key that takes the tool, as tooltips show it; null for none.</summary>
    public string? FindGesture(ModeTool tool)
    {
        KeyBinding? binding = _bindings.Get(Section + "." + tool.Id);
        if (binding is null)
        {
            return null;
        }

        return binding.Gesture;
    }

    /// <summary>The tool the key takes, or null.</summary>
    public ModeTool? Find(ViewportKey key, ChordModifiers modifiers)
    {
        for (int i = 0; i < _groups.Count; i++)
        {
            IReadOnlyList<ModeTool> tools = _groups[i].Tools;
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
    public ModeTool? FindTool(SceneEntity entity)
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

    public ModeToolGroup? FindGroup(ModeTool? tool)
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
