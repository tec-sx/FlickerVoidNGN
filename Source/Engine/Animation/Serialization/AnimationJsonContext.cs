using System.Text.Json;
using System.Text.Json.Serialization;

using FlickerVoid.Engine.Animation.Animators;
using FlickerVoid.Engine.Animation.BlendSpaces;
using FlickerVoid.Engine.Animation.Characters;
using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Compression;
using FlickerVoid.Engine.Animation.Frames;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Graphs.Nodes;
using FlickerVoid.Engine.Animation.Logic;
using FlickerVoid.Engine.Animation.Scripting;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Animation.Sockets;
using FlickerVoid.Engine.Animation.Timelines;
using FlickerVoid.Engine.Runtime.Serialization;

namespace FlickerVoid.Engine.Animation.Serialization;

/// <summary>Source-generated JSON for the animation files, the pose graph nodes and the components: comments and trailing commas allowed, unknown properties rejected.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    UseStringEnumConverter = true,
    Converters = [typeof(Vector2JsonConverter), typeof(Vector3JsonConverter), typeof(QuaternionJsonConverter), typeof(TagJsonConverter)])]
[JsonSerializable(typeof(SkeletonFile))]
[JsonSerializable(typeof(ClipFile))]
[JsonSerializable(typeof(BlendSpaceFile))]
[JsonSerializable(typeof(CharacterFile))]
[JsonSerializable(typeof(CompressionPresetFile))]
[JsonSerializable(typeof(CharacterPrototype))]
[JsonSerializable(typeof(MeshAnimator))]
[JsonSerializable(typeof(PlacedCharacter))]
[JsonSerializable(typeof(Animator))]
[JsonSerializable(typeof(AnimationParameters))]
[JsonSerializable(typeof(SocketAttachment))]
[JsonSerializable(typeof(PoseGraphFile))]
[JsonSerializable(typeof(OutputNode))]
[JsonSerializable(typeof(ScopeNode))]
[JsonSerializable(typeof(ClipNode))]
[JsonSerializable(typeof(BlendSpaceNode))]
[JsonSerializable(typeof(BlendNode))]
[JsonSerializable(typeof(BlendByMaskNode))]
[JsonSerializable(typeof(AdditiveNode))]
[JsonSerializable(typeof(OverrideNode))]
[JsonSerializable(typeof(SmoothBlendNode))]
[JsonSerializable(typeof(BlendByValueNode))]
[JsonSerializable(typeof(MirrorNode))]
[JsonSerializable(typeof(StoredPoseNode))]
[JsonSerializable(typeof(LodMaskNode))]
[JsonSerializable(typeof(SwitchByLodNode))]
[JsonSerializable(typeof(SwitchByTagNode))]
[JsonSerializable(typeof(ParameterNode))]
[JsonSerializable(typeof(RemapNode))]
[JsonSerializable(typeof(CurveNode))]
[JsonSerializable(typeof(SpringNode))]
[JsonSerializable(typeof(SelectNode))]
[JsonSerializable(typeof(LimbIkNode))]
[JsonSerializable(typeof(LookNode))]
[JsonSerializable(typeof(FeetNode))]
[JsonSerializable(typeof(JiggleNode))]
[JsonSerializable(typeof(ImpulseNode))]
[JsonSerializable(typeof(WarpNode))]
[JsonSerializable(typeof(StrideWarpNode))]
[JsonSerializable(typeof(OrientationWarpNode))]
[JsonSerializable(typeof(LeanNode))]
[JsonSerializable(typeof(LocomotionStyleNode))]
[JsonSerializable(typeof(TwistNode))]
[JsonSerializable(typeof(SlopeWarpNode))]
[JsonSerializable(typeof(SteeringWarpNode))]
[JsonSerializable(typeof(PlayClip))]
[JsonSerializable(typeof(PlayTimelineEffect))]
[JsonSerializable(typeof(PlayTimelineNode))]
[JsonSerializable(typeof(ShotTimelines))]
[JsonSerializable(typeof(TimelineStance))]
[JsonSerializable(typeof(WarpClip))]
[JsonSerializable(typeof(LookClip))]
[JsonSerializable(typeof(ReachClip))]
[JsonSerializable(typeof(AttachClip))]
[JsonSerializable(typeof(SoundClip))]
[JsonSerializable(typeof(MotionMapFile))]
[JsonSerializable(typeof(SavedAnimation))]
[JsonSerializable(typeof(ParameterCondition))]
[JsonSerializable(typeof(AnimationTagCondition))]
[JsonSerializable(typeof(StateDoneCondition))]
public sealed partial class AnimationJsonContext : JsonSerializerContext;
