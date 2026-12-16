using System;
using System.Collections.Generic;

using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Editor.Core.Setups.Files;

/// <summary>The kinds of node, condition, timeline clip and timeline block the game declares, by name and by C# type both ways.</summary>
public sealed class SetupKinds
{
    private readonly Dictionary<string, Type> _nodes = new Dictionary<string, Type>(StringComparer.Ordinal);
    private readonly Dictionary<Type, string> _names = new Dictionary<Type, string>();
    private readonly Dictionary<Type, string> _nodeNames = new Dictionary<Type, string>();
    private readonly Dictionary<Type, string> _conditionNames = new Dictionary<Type, string>();
    private readonly Dictionary<Type, string> _clipNames = new Dictionary<Type, string>();
    private readonly Dictionary<Type, string> _blockNames = new Dictionary<Type, string>();
    private readonly Dictionary<string, Type> _blocks = new Dictionary<string, Type>(StringComparer.Ordinal);

    public SetupKinds(AnimationTypes types)
    {
        Types = types;
        foreach (string name in types.NodeNames)
        {
            GraphNode node = types.CreateNode(name)!;
            Type type = node.GetType();
            _nodes[name] = type;
            _names[type] = name;
            _nodeNames[type] = name;
        }

        foreach (string name in types.ConditionNames)
        {
            AnimationCondition condition = types.CreateCondition(name)!;
            _names[condition.GetType()] = name;
            _conditionNames[condition.GetType()] = name;
        }

        foreach (string name in types.TimelineClipNames)
        {
            TimelineClip clip = types.CreateTimelineClip(name)!;
            _names[clip.GetType()] = name;
            _clipNames[clip.GetType()] = name;
        }

        foreach (string name in types.TimelineBlockNames)
        {
            TimelineBlock block = types.CreateTimelineBlock(name)!;
            _blocks[name] = block.GetType();
            _blockNames[block.GetType()] = name;
        }
    }

    public AnimationTypes Types { get; }

    /// <summary>The node types by the name files give them, in the order the game declared them.</summary>
    public IReadOnlyDictionary<string, Type> Nodes
    {
        get
        {
            return _nodes;
        }
    }

    public IReadOnlyDictionary<string, Type> Blocks
    {
        get
        {
            return _blocks;
        }
    }

    /// <summary>The name a file gives the kind of node, condition or timeline clip; null for any other type.</summary>
    public string? FindName(Type type)
    {
        string? name;
        if (_names.TryGetValue(type, out name))
        {
            return name;
        }

        return null;
    }

    /// <summary>A new part of the type as the game makes it: by its kind's maker for a node, condition, clip or block, else by its own constructor.</summary>
    public object Create(Type type)
    {
        string? name;
        if (_nodeNames.TryGetValue(type, out name))
        {
            return Types.CreateNode(name)!;
        }

        if (_conditionNames.TryGetValue(type, out name))
        {
            return Types.CreateCondition(name)!;
        }

        if (_clipNames.TryGetValue(type, out name))
        {
            return Types.CreateTimelineClip(name)!;
        }

        if (_blockNames.TryGetValue(type, out name))
        {
            return Types.CreateTimelineBlock(name)!;
        }

        return Activator.CreateInstance(type, true)!;
    }
}
