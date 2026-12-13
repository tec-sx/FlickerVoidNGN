using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Compression;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Scripting;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Creations;
using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Geometry;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Animation;

/// <summary>Adds animation to a game.</summary>
public static class AnimationGameExtensions
{
    /// <summary>
    /// Adds the <c>animator</c>, <c>animationParameters</c>, <c>socketAttachment</c>, <c>meshAnimator</c>, <c>character</c> (a placed
    /// character file, its body spawned as a creation part playing its own takes) and <c>shotTimelines</c> components, the
    /// <c>playTimeline</c> effect and flow node, the
    /// skeleton, clip, blend space and pose graph file kinds with their schemas, the pose graph's node types as data types, the
    /// frame's <see cref="SkinPalette"/> (a service the game's renderers are set up with, after <c>AddRendering</c>) and the
    /// <see cref="AnimationSystem"/> (a frame system and service) that fills it, finding what characters play through the
    /// <see cref="IContentManager"/> service once there is one and sending the events they pass on the game's events, the setups'
    /// conditions (<c>parameter</c>, <c>animationTag</c>, <c>stateDone</c>), the motion map file kind, the binding sources (a
    /// service) and saveable characters' animation in saves. Adding it again does nothing.
    /// </summary>
    public static AnimationSystem AddAnimation(this Game game)
    {
        if (game.Services.GetService<AnimationSystem>() is { } added)
        {
            return added;
        }

        game.Spawner.Register("animator", AnimationJsonContext.Default.Animator);
        game.Spawner.Register("animationParameters", AnimationJsonContext.Default.AnimationParameters);
        game.Spawner.Register("socketAttachment", AnimationJsonContext.Default.SocketAttachment);
        game.Spawner.Register("meshAnimator", AnimationJsonContext.Default.MeshAnimator);
        game.Spawner.Register("character", AnimationJsonContext.Default.PlacedCharacter);
        game.Spawner.Register("shotTimelines", AnimationJsonContext.Default.ShotTimelines);
        game.Schemas.AddFile("skeleton", SkeletonFile.Extension, static () => AnimationJsonContext.Default.SkeletonFile);
        game.Schemas.AddFile("clip", ClipFile.Extension, static () => AnimationJsonContext.Default.ClipFile);
        game.Schemas.AddFile("blend", BlendSpaceFile.Extension, static () => AnimationJsonContext.Default.BlendSpaceFile);
        game.Schemas.AddFile("character", CharacterFile.Extension, static () => AnimationJsonContext.Default.CharacterFile);
        game.Schemas.AddFile("compression", CompressionPresetFile.Extension, static () => AnimationJsonContext.Default.CompressionPresetFile);
        game.Schemas.AddFile("motions", MotionMapFile.Extension, static () => AnimationJsonContext.Default.MotionMapFile);
        AddPoseGraphs(game);
        SkinPalette palette = new();
        game.Services.AddService(palette);
        ILogger<AnimationSystem> logger = game.LoggerFactory.CreateLogger<AnimationSystem>();
        AnimationSystem animation = new(game.World, palette, () => game.Services.GetService<IContentManager>(), () => game.Jobs)
        {
            Types = game.Data,
            Events = game.Events,
            Ground = () => game.Services.GetService<IGroundProbe>(),
            Facts = game.Facts,
            Services = game.Services,
            Logger = logger,
        };
        game.FrameSystems.Add(animation);
        game.Services.AddService(animation);
        game.Services.AddService(animation.Bindings);
        game.SaveStates.Add<SavedAnimation>("animation", animation.Save, animation.Restore);
        CreationParts parts = game.AddCreations();
        ILogger<PlacedCharacters> placedLogger = game.LoggerFactory.CreateLogger<PlacedCharacters>();
        PlacedCharacters placed = new(game.World, parts, () => game.Services.GetService<IContentManager>(), placedLogger);
        game.FrameSystems.Add(placed);
        game.Services.GetService<SceneRendererSetup>()?.Add(renderer => renderer.Skins = palette);
        return animation;
    }

    private static void AddPoseGraphs(Game game)
    {
        game.Data.AddPoseGraphTypes();
        game.Schemas.AddFile("anim", PoseGraphFile.Extension, () => game.Data.Options.GetTypeInfo(typeof(PoseGraphFile)));
    }

    /// <summary>
    /// Registers what pose graph files (<c>.fvanim</c>) hold by <c>$type</c> on <paramref name="data"/>: the graph nodes, the logic's
    /// conditions and effects, the flow node that plays a timeline and the timelines' clips; the setup editor reads its files with them.
    /// </summary>
    public static void AddPoseGraphTypes(this DataTypes data)
    {
        data.AddResolver(AnimationJsonContext.Default);
        data.RegisterDerived<GraphNode, OutputNode>("output");
        data.RegisterDerived<GraphNode, ScopeNode>("scope");
        data.RegisterDerived<GraphNode, ClipNode>("clip");
        data.RegisterDerived<GraphNode, BlendSpaceNode>("blendSpace");
        data.RegisterDerived<GraphNode, BlendNode>("blend");
        data.RegisterDerived<GraphNode, BlendByMaskNode>("blendByMask");
        data.RegisterDerived<GraphNode, AdditiveNode>("additive");
        data.RegisterDerived<GraphNode, OverrideNode>("override");
        data.RegisterDerived<GraphNode, SmoothBlendNode>("smoothBlend");
        data.RegisterDerived<GraphNode, BlendByValueNode>("blendByValue");
        data.RegisterDerived<GraphNode, MirrorNode>("mirror");
        data.RegisterDerived<GraphNode, StoredPoseNode>("storedPose");
        data.RegisterDerived<GraphNode, LodMaskNode>("lodMask");
        data.RegisterDerived<GraphNode, SwitchByLodNode>("switchByLod");
        data.RegisterDerived<GraphNode, SwitchByTagNode>("switchByTag");
        data.RegisterDerived<GraphNode, ParameterNode>("parameter");
        data.RegisterDerived<GraphNode, RemapNode>("remap");
        data.RegisterDerived<GraphNode, CurveNode>("curve");
        data.RegisterDerived<GraphNode, SpringNode>("spring");
        data.RegisterDerived<GraphNode, SelectNode>("select");
        data.RegisterDerived<GraphNode, LimbIkNode>("limbIk");
        data.RegisterDerived<GraphNode, LookNode>("look");
        data.RegisterDerived<GraphNode, FeetNode>("feet");
        data.RegisterDerived<GraphNode, JiggleNode>("jiggle");
        data.RegisterDerived<GraphNode, ImpulseNode>("impulse");
        data.RegisterDerived<GraphNode, WarpNode>("warp");
        data.RegisterDerived<GraphNode, StrideWarpNode>("strideWarp");
        data.RegisterDerived<GraphNode, OrientationWarpNode>("orientationWarp");
        data.RegisterDerived<GraphNode, LeanNode>("lean");
        data.RegisterDerived<GraphNode, LocomotionStyleNode>("locomotionStyle");
        data.RegisterDerived<GraphNode, TwistNode>("twist");
        data.RegisterDerived<GraphNode, SlopeWarpNode>("slopeWarp");
        data.RegisterDerived<GraphNode, SteeringWarpNode>("steeringWarp");
        data.RegisterDerived<Condition, ParameterCondition>("parameter");
        data.RegisterDerived<Condition, AnimationTagCondition>("animationTag");
        data.RegisterDerived<Condition, StateDoneCondition>("stateDone");
        data.RegisterDerived<Effect, PlayTimelineEffect>("playTimeline");
        data.RegisterDerived<FlowNode, PlayTimelineNode>("playTimeline");
        data.RegisterDerived<TimelineClip, PlayClip>("play");
        data.RegisterDerived<TimelineClip, WarpClip>("warp");
        data.RegisterDerived<TimelineClip, LookClip>("look");
        data.RegisterDerived<TimelineClip, ReachClip>("reach");
        data.RegisterDerived<TimelineClip, AttachClip>("attach");
        data.RegisterDerived<TimelineClip, SoundClip>("sound");
    }
}
