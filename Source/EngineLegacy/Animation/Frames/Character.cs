using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Poses;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Animation.Frames;

/// <summary>
/// A drawn character the animation system poses: its entity and mesh, the binding that skins the mesh's rig from its body's poses,
/// where its skins go in the frame's palette, and the pose in model space, the skins and the box it last worked out, which a
/// frame whose pose did not change writes again in place of working them out. Its body's first channels are the mesh's morphs,
/// which it writes as the morphs' weights.
/// </summary>
internal abstract class Character
{
    private readonly JointTransform[] _skins;
    private readonly Vector4[] _joints;
    private readonly Vector4[] _scales;
    private readonly SkinReach _reach;
    private Bounds _bounds;
    private bool _skinned;
    private bool _skinnedScaled;

    protected Character(Entity entity, string mesh, RigBinding binding, SkinReach reach, int version)
    {
        Entity = entity;
        Mesh = mesh;
        Binding = binding;
        Version = version;
        _reach = reach;
        Model = new JointTransform[binding.Skeleton.JointCount];
        int joints = binding.Rig.JointCount;
        _skins = new JointTransform[joints];
        _joints = new Vector4[joints * 2];
        _scales = new Vector4[joints];
    }

    public Entity Entity { get; }

    public string Mesh { get; }

    public RigBinding Binding { get; }

    /// <summary>The library's version the character was made from; one made from an older version is made again.</summary>
    public int Version { get; }

    /// <summary>The pose in the skeleton's space, as last skinned.</summary>
    public JointTransform[] Model { get; }

    /// <summary>Where its skins go in this frame's palette.</summary>
    public SkinPose Room { get; set; }

    /// <summary>The frame it was last gathered in; one gathered in no frame since the last is forgotten.</summary>
    public int Frame { get; set; }

    /// <summary>Whether the pose must be worked out again this frame.</summary>
    public bool Changed { get; protected set; }

    /// <summary>Whether its skins need their scales.</summary>
    public abstract bool Scaled { get; }

    /// <summary>The pose in parent space, as last worked out.</summary>
    protected abstract PoseBuffer Pose { get; }

    /// <summary>Works out the frame's pose when it changed; on any thread, as each character keeps to its own memory.</summary>
    public abstract void Update();

    /// <summary>
    /// Turns a changed pose into model space, skins and the box the skin stays in, then writes the skins and box into the room
    /// reserved in the palette; on any thread.
    /// </summary>
    public void Skin(SkinPalette palette)
    {
        bool scaled = Room.ScaleOffset >= 0;
        if (Changed || !_skinned || scaled != _skinnedScaled)
        {
            PoseMath.ToModel(Pose, Binding.Skeleton.Parents, Model);
            Span<Vector4> scales = default;
            if (scaled)
            {
                scales = _scales;
            }

            Binding.ToSkin(Model, _skins, _joints, scales);
            _bounds = _reach.Measure(_skins);
            _skinned = true;
            _skinnedScaled = scaled;
        }

        Span<Vector4> joints = palette.GetJoints(Room);
        _joints.CopyTo(joints);
        if (scaled)
        {
            Span<Vector4> roomScales = palette.GetScales(Room);
            _scales.CopyTo(roomScales);
        }

        Span<float> morphs = palette.GetMorphs(Room);
        ReadOnlySpan<float> channels = Pose.Channels;
        int weighed = Math.Min(morphs.Length, Pose.ChannelCount);
        channels[..weighed].CopyTo(morphs);
        palette.SetBounds(Room, _bounds);
    }
}
