using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Gameplay.Animation.Traits;

namespace Straylight.Framework.Gameplay.Animation;

/// <summary>
/// The kinds of pose graph node, machine condition and timeline clip animation files hold, by the name they give in <c>type</c>,
/// the blocks timeline files may hold, the ways to find a clip's phases, and the traits every actor has. The animation
/// declares its own; an extension or a kit adds its kinds before the first file is read.
/// </summary>
public sealed class AnimationTypes
{
    private readonly Dictionary<string, Func<GraphNode>> _nodes = new Dictionary<string, Func<GraphNode>>(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<AnimationCondition>> _conditions = new Dictionary<string, Func<AnimationCondition>>(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<TimelineClip>> _clips = new Dictionary<string, Func<TimelineClip>>(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<TimelineBlock>> _blocks = new Dictionary<string, Func<TimelineBlock>>(StringComparer.Ordinal);
    private readonly Dictionary<string, ClipPhases> _phases = new Dictionary<string, ClipPhases>(StringComparer.Ordinal);
    private readonly List<ActorTrait> _traits = new List<ActorTrait>();

    /// <summary>The fields a timeline file reads itself, which no block may take.</summary>
    private static readonly string[] TimelineFields = new string[] { "bindings", "lanes", "motion", "atEnd", "canBeCut", "cutUntil" };

    public AnimationTypes()
    {
        RegisterNode("output", CreateOutputNode);
        RegisterNode("scope", CreateScopeNode);
        RegisterNode("clip", CreateClipNode);
        RegisterNode("blendSpace", CreateBlendSpaceNode);
        RegisterNode("blend", CreateBlendNode);
        RegisterNode("blendByMask", CreateBlendByMaskNode);
        RegisterNode("additive", CreateAdditiveNode);
        RegisterNode("override", CreateOverrideNode);
        RegisterNode("smoothBlend", CreateSmoothBlendNode);
        RegisterNode("blendByValue", CreateBlendByValueNode);
        RegisterNode("mirror", CreateMirrorNode);
        RegisterNode("storedPose", CreateStoredPoseNode);
        RegisterNode("lodMask", CreateLodMaskNode);
        RegisterNode("switchByLod", CreateSwitchByLodNode);
        RegisterNode("switchByTag", CreateSwitchByTagNode);
        RegisterNode("parameter", CreateParameterNode);
        RegisterNode("remap", CreateRemapNode);
        RegisterNode("curve", CreateCurveNode);
        RegisterNode("spring", CreateSpringNode);
        RegisterNode("select", CreateSelectNode);
        RegisterNode("limbIk", CreateLimbIkNode);
        RegisterNode("look", CreateLookNode);
        RegisterNode("jiggle", CreateJiggleNode);
        RegisterNode("impulse", CreateImpulseNode);
        RegisterNode("warp", CreateWarpNode);
        RegisterNode("twist", CreateTwistNode);
        RegisterCondition("parameter", CreateParameterCondition);
        RegisterCondition("animationTag", CreateAnimationTagCondition);
        RegisterCondition("stateDone", CreateStateDoneCondition);
        RegisterTimelineClip("play", CreatePlayClip);
        RegisterTimelineClip("warp", CreateWarpClip);
        RegisterTimelineClip("look", CreateLookClip);
        RegisterTimelineClip("reach", CreateReachClip);
        RegisterTimelineClip("attach", CreateAttachClip);
        RegisterTimelineClip("sound", CreateSoundClip);
    }

    /// <summary>The traits registered, each at its slot.</summary>
    public IReadOnlyList<ActorTrait> Traits => _traits;

    /// <summary>The kinds of node files may name, in the order they were declared, for tools that offer them.</summary>
    public IReadOnlyCollection<string> NodeNames => _nodes.Keys;

    public IReadOnlyCollection<string> ConditionNames => _conditions.Keys;

    public IReadOnlyCollection<string> TimelineClipNames => _clips.Keys;

    public IReadOnlyCollection<string> TimelineBlockNames => _blocks.Keys;

    public void RegisterNode(string name, Func<GraphNode> create)
    {
        if (!_nodes.TryAdd(name, create))
        {
            throw new InvalidOperationException("The pose graph node '" + name + "' was declared twice.");
        }
    }

    public void RegisterCondition(string name, Func<AnimationCondition> create)
    {
        if (!_conditions.TryAdd(name, create))
        {
            throw new InvalidOperationException("The animation condition '" + name + "' was declared twice.");
        }
    }

    public void RegisterTimelineClip(string name, Func<TimelineClip> create)
    {
        if (!_clips.TryAdd(name, create))
        {
            throw new InvalidOperationException("The timeline clip '" + name + "' was declared twice.");
        }
    }

    /// <summary>Adds a trait to every animated thing from now on, giving it the next slot.</summary>
    public void RegisterTrait(ActorTrait trait)
    {
        if (FindTrait(trait.Name) is not null)
        {
            throw new InvalidOperationException("The animation trait '" + trait.Name + "' was declared twice.");
        }

        if (trait.Slot >= 0)
        {
            throw new InvalidOperationException("The animation trait '" + trait.Name + "' is registered with other kinds already.");
        }

        trait.Slot = _traits.Count;
        _traits.Add(trait);
    }

    public ActorTrait? FindTrait(string name)
    {
        for (int index = 0; index < _traits.Count; index++)
        {
            if (_traits[index].Name == name)
            {
                return _traits[index];
            }
        }

        return null;
    }

    /// <summary>Whether the path names an actor file: an <c>.slactor</c>, or a file of a type a trait brings.</summary>
    public bool IsActorFile(string path)
    {
        if (path.EndsWith(ActorFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        for (int index = 0; index < _traits.Count; index++)
        {
            string type = _traits[index].FileType;
            if (type.Length > 0 && path.EndsWith(type, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Adds a block timeline files may hold under the name, which an extension reads, such as where the player stands.</summary>
    public void RegisterTimelineBlock(string name, Func<TimelineBlock> create)
    {
        if (Array.IndexOf(TimelineFields, name) >= 0)
        {
            throw new InvalidOperationException("The timeline block '" + name + "' is a field the timeline reads itself.");
        }

        if (!_blocks.TryAdd(name, create))
        {
            throw new InvalidOperationException("The timeline block '" + name + "' was declared twice.");
        }
    }

    /// <summary>Adds a way to find the phases of a clip, which a blend space keeps its clips in step by when its file names it.</summary>
    public void RegisterPhases(string name, ClipPhases phases)
    {
        if (!_phases.TryAdd(name, phases))
        {
            throw new InvalidOperationException("The phases '" + name + "' were declared twice.");
        }
    }

    public ClipPhases? FindPhases(string name)
    {
        ClipPhases? phases;
        if (_phases.TryGetValue(name, out phases))
        {
            return phases;
        }

        return null;
    }

    /// <summary>A new node of the kind, or null for a kind nobody declared.</summary>
    public GraphNode? CreateNode(string name)
    {
        Func<GraphNode>? create;
        if (_nodes.TryGetValue(name, out create))
        {
            return create();
        }

        return null;
    }

    public AnimationCondition? CreateCondition(string name)
    {
        Func<AnimationCondition>? create;
        if (_conditions.TryGetValue(name, out create))
        {
            return create();
        }

        return null;
    }

    public TimelineClip? CreateTimelineClip(string name)
    {
        Func<TimelineClip>? create;
        if (_clips.TryGetValue(name, out create))
        {
            return create();
        }

        return null;
    }

    public TimelineBlock? CreateTimelineBlock(string name)
    {
        Func<TimelineBlock>? create;
        if (_blocks.TryGetValue(name, out create))
        {
            return create();
        }

        return null;
    }

    /// <summary>Each trait's part of the actor file, by slot; empty when no trait is registered.</summary>
    internal object?[] ReadTraits(JsonElement data, AnimationReader reader)
    {
        if (_traits.Count == 0)
        {
            return Array.Empty<object?>();
        }

        object?[] parts = new object?[_traits.Count];
        for (int slot = 0; slot < parts.Length; slot++)
        {
            parts[slot] = _traits[slot].Read(data, reader);
        }

        return parts;
    }

    /// <summary>Reads each registered block the timeline file holds into <paramref name="blocks"/>, by its name.</summary>
    internal void ReadTimelineBlocks(JsonElement data, AnimationReader reader, Dictionary<string, TimelineBlock> blocks)
    {
        foreach (KeyValuePair<string, Func<TimelineBlock>> pair in _blocks)
        {
            JsonElement found;
            if (!reader.Find(data, pair.Key, JsonValueKind.Object, out found))
            {
                continue;
            }

            TimelineBlock block = pair.Value();
            block.Read(found, reader);
            blocks[pair.Key] = block;
        }
    }

    private static GraphNode CreateOutputNode()
    {
        return new OutputNode();
    }

    private static GraphNode CreateScopeNode()
    {
        return new ScopeNode();
    }

    private static GraphNode CreateClipNode()
    {
        return new ClipNode();
    }

    private static GraphNode CreateBlendSpaceNode()
    {
        return new BlendSpaceNode();
    }

    private static GraphNode CreateBlendNode()
    {
        return new BlendNode();
    }

    private static GraphNode CreateBlendByMaskNode()
    {
        return new BlendByMaskNode();
    }

    private static GraphNode CreateAdditiveNode()
    {
        return new AdditiveNode();
    }

    private static GraphNode CreateOverrideNode()
    {
        return new OverrideNode();
    }

    private static GraphNode CreateSmoothBlendNode()
    {
        return new SmoothBlendNode();
    }

    private static GraphNode CreateBlendByValueNode()
    {
        return new BlendByValueNode();
    }

    private static GraphNode CreateMirrorNode()
    {
        return new MirrorNode();
    }

    private static GraphNode CreateStoredPoseNode()
    {
        return new StoredPoseNode();
    }

    private static GraphNode CreateLodMaskNode()
    {
        return new LodMaskNode();
    }

    private static GraphNode CreateSwitchByLodNode()
    {
        return new SwitchByLodNode();
    }

    private static GraphNode CreateSwitchByTagNode()
    {
        return new SwitchByTagNode();
    }

    private static GraphNode CreateParameterNode()
    {
        return new ParameterNode();
    }

    private static GraphNode CreateRemapNode()
    {
        return new RemapNode();
    }

    private static GraphNode CreateCurveNode()
    {
        return new CurveNode();
    }

    private static GraphNode CreateSpringNode()
    {
        return new SpringNode();
    }

    private static GraphNode CreateSelectNode()
    {
        return new SelectNode();
    }

    private static GraphNode CreateLimbIkNode()
    {
        return new LimbIkNode();
    }

    private static GraphNode CreateLookNode()
    {
        return new LookNode();
    }

    private static GraphNode CreateJiggleNode()
    {
        return new JiggleNode();
    }

    private static GraphNode CreateImpulseNode()
    {
        return new ImpulseNode();
    }

    private static GraphNode CreateWarpNode()
    {
        return new WarpNode();
    }

    private static GraphNode CreateTwistNode()
    {
        return new TwistNode();
    }

    private static AnimationCondition CreateParameterCondition()
    {
        return new ParameterCondition();
    }

    private static AnimationCondition CreateAnimationTagCondition()
    {
        return new AnimationTagCondition();
    }

    private static AnimationCondition CreateStateDoneCondition()
    {
        return new StateDoneCondition();
    }

    private static TimelineClip CreatePlayClip()
    {
        return new PlayClip();
    }

    private static TimelineClip CreateWarpClip()
    {
        return new WarpClip();
    }

    private static TimelineClip CreateLookClip()
    {
        return new LookClip();
    }

    private static TimelineClip CreateReachClip()
    {
        return new ReachClip();
    }

    private static TimelineClip CreateAttachClip()
    {
        return new AttachClip();
    }

    private static TimelineClip CreateSoundClip()
    {
        return new SoundClip();
    }
}
