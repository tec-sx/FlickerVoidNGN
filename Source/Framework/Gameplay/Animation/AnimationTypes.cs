using System;
using System.Collections.Generic;

using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Framework.Gameplay.Animation;

/// <summary>
/// The kinds of pose graph node, machine condition and timeline clip animation files hold, by the name they give in <c>type</c>.
/// The animation declares its own; a kit adds its kinds before the first setup is read.
/// </summary>
public sealed class AnimationTypes
{
    private readonly Dictionary<string, Func<GraphNode>> _nodes = new Dictionary<string, Func<GraphNode>>(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<AnimationCondition>> _conditions = new Dictionary<string, Func<AnimationCondition>>(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<TimelineClip>> _clips = new Dictionary<string, Func<TimelineClip>>(StringComparer.Ordinal);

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
        RegisterNode("feet", CreateFeetNode);
        RegisterNode("jiggle", CreateJiggleNode);
        RegisterNode("impulse", CreateImpulseNode);
        RegisterNode("warp", CreateWarpNode);
        RegisterNode("strideWarp", CreateStrideWarpNode);
        RegisterNode("orientationWarp", CreateOrientationWarpNode);
        RegisterNode("lean", CreateLeanNode);
        RegisterNode("locomotionStyle", CreateLocomotionStyleNode);
        RegisterNode("twist", CreateTwistNode);
        RegisterNode("slopeWarp", CreateSlopeWarpNode);
        RegisterNode("steeringWarp", CreateSteeringWarpNode);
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

    private static GraphNode CreateFeetNode()
    {
        return new FeetNode();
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

    private static GraphNode CreateStrideWarpNode()
    {
        return new StrideWarpNode();
    }

    private static GraphNode CreateOrientationWarpNode()
    {
        return new OrientationWarpNode();
    }

    private static GraphNode CreateLeanNode()
    {
        return new LeanNode();
    }

    private static GraphNode CreateLocomotionStyleNode()
    {
        return new LocomotionStyleNode();
    }

    private static GraphNode CreateTwistNode()
    {
        return new TwistNode();
    }

    private static GraphNode CreateSlopeWarpNode()
    {
        return new SlopeWarpNode();
    }

    private static GraphNode CreateSteeringWarpNode()
    {
        return new SteeringWarpNode();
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
