using System.Numerics;

using FlickerVoid.Engine.Animation.Animators;
using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Poses;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Rendering.Meshes;

namespace FlickerVoid.Engine.Animation.Frames;

/// <summary>
/// One mesh playing a take of its own rig: the rig's shared playback, the take, the time, its pose, and the skins it last wrote,
/// which a frame whose pose did not change copies into the palette again in place of posing it.
/// </summary>
internal sealed class MeshCharacter
{
    private readonly JointTransform[] _skins;
    private readonly Vector4[] _joints;
    private readonly Vector4[] _scales;
    private bool _posed;

    public MeshCharacter(string mesh, RigPlayback playback)
    {
        Mesh = mesh;
        Playback = playback;
        Pose = playback.Body.CreatePose();
        Model = new JointTransform[playback.Skeleton.JointCount];
        int joints = playback.Rig.JointCount;
        _skins = new JointTransform[joints];
        _joints = new Vector4[joints * 2];
        _scales = new Vector4[joints];
    }

    public string Mesh { get; }

    public RigPlayback Playback { get; }

    public PoseBuffer Pose { get; }

    /// <summary>The pose in the skeleton's space, as last evaluated.</summary>
    public JointTransform[] Model { get; }

    /// <summary>The take's name as the animator named it, and the take it found.</summary>
    public string? TakeName { get; private set; }

    public PlayedTake? Take { get; private set; }

    public float Time { get; private set; }

    /// <summary>Whether the pose must be evaluated again this frame.</summary>
    public bool Changed { get; private set; }

    /// <summary>Where its skins go in this frame's palette.</summary>
    public SkinPose Room { get; set; }

    /// <summary>The frame it was last gathered in; one gathered in no frame since the last is forgotten.</summary>
    public int Frame { get; set; }

    /// <summary>
    /// Plays the named take from <paramref name="time"/> on by <paramref name="step"/> seconds and returns where it got to: a
    /// looping take's time wraps at its end, so it never grows past what a float holds well, and any other holds at its end. The
    /// pose changes when the take or the time did, or it was never posed.
    /// </summary>
    public float Play(string? takeName, float time, float step)
    {
        bool sameTake = _posed && string.Equals(takeName, TakeName, StringComparison.Ordinal);
        if (!sameTake)
        {
            TakeName = takeName;
            Take = Playback.FindTake(takeName);
        }

        float advanced = Advance(time, step);
        Changed = !sameTake || advanced != Time;
        Time = advanced;
        return advanced;
    }

    /// <summary>Poses the mesh when it changed, then writes its skins into the room reserved in the palette.</summary>
    public void Evaluate(SkinPalette palette)
    {
        bool scaled = Room.ScaleOffset >= 0;
        if (Changed || !_posed)
        {
            if (Take is { } take)
            {
                ClipSampler.Sample(take.Binding, Time, Pose);
            }
            else
            {
                Pose.CopyFrom(Playback.Body.RestPose);
            }

            PoseMath.ToModel(Pose, Playback.Skeleton.Parents, Model);
            Span<Vector4> scales = default;
            if (scaled)
            {
                scales = _scales;
            }

            Playback.Binding.ToSkin(Model, _skins, _joints, scales);
            _posed = true;
        }

        Span<Vector4> joints = palette.GetJoints(Room);
        _joints.CopyTo(joints);
        if (scaled)
        {
            Span<Vector4> roomScales = palette.GetScales(Room);
            _scales.CopyTo(roomScales);
        }
    }

    private float Advance(float time, float step)
    {
        float advanced = time + step;
        if (Take is not { } take || step == 0)
        {
            return advanced;
        }

        Clip clip = take.Binding.Clip;
        float duration = clip.Duration;
        if (duration <= 0)
        {
            return 0;
        }

        if (!clip.Loop)
        {
            return Math.Clamp(advanced, 0, duration);
        }

        float wrapped = advanced % duration;
        if (wrapped < 0)
        {
            wrapped += duration;
        }

        return wrapped;
    }
}
