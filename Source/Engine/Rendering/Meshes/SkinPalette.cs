using System.Numerics;

namespace FlickerVoid.Engine.Rendering.Meshes;

/// <summary>
/// The frame's posed skins: for each posed mesh, by its entity, the transform of every joint of its model's rig, as a dual
/// quaternion (two float4s: the rotation, then half the translation times it), all in one array the renderer uploads once a
/// frame, with a float4 scale per joint beside them for meshes whose joints scale, and whether the pose changed since the frame
/// before. Whatever animates meshes, such as the animation module, reserves each mesh's room on one thread, then may fill the
/// reserved rooms on many; a mesh with no room this frame draws in its bind pose.
/// </summary>
public sealed class SkinPalette
{
    private readonly Dictionary<int, SkinPose> _poses = [];
    private Vector4[] _joints = new Vector4[512];
    private Vector4[] _scales = new Vector4[64];
    private int _jointCount;
    private int _scaleCount;

    /// <summary>Counts the frames begun, so a renderer can tell a new frame's palette from one it has uploaded.</summary>
    public int Frame { get; private set; }

    public int Count => _poses.Count;

    /// <summary>Every reserved joint, two float4s each, in order.</summary>
    public ReadOnlySpan<Vector4> Joints => _joints.AsSpan(0, _jointCount * 2);

    /// <summary>Every reserved scale, a float4 each, in order.</summary>
    public ReadOnlySpan<Vector4> Scales => _scales.AsSpan(0, _scaleCount);

    /// <summary>Starts a frame: no mesh is posed yet.</summary>
    public void Begin()
    {
        _poses.Clear();
        _jointCount = 0;
        _scaleCount = 0;
        Frame++;
    }

    /// <summary>
    /// Reserves room for a mesh's joints, and their scales when it has scaled joints. Reserve every mesh before filling any:
    /// a reservation may move the joints already reserved.
    /// </summary>
    public SkinPose Reserve(int entity, int jointCount, bool scaled, bool changed)
    {
        int needed = (_jointCount + jointCount) * 2;
        if (needed > _joints.Length)
        {
            int size = (int)BitOperations.RoundUpToPowerOf2((uint)needed);
            Array.Resize(ref _joints, size);
        }

        int scaleOffset = -1;
        if (scaled)
        {
            int scales = _scaleCount + jointCount;
            if (scales > _scales.Length)
            {
                int size = (int)BitOperations.RoundUpToPowerOf2((uint)scales);
                Array.Resize(ref _scales, size);
            }

            scaleOffset = _scaleCount;
            _scaleCount = scales;
        }

        SkinPose pose = new(_jointCount, jointCount, scaleOffset, changed);
        _jointCount += jointCount;
        _poses[entity] = pose;
        return pose;
    }

    /// <summary>The reserved joints of a pose, two float4s each: the rotation, then the dual part.</summary>
    public Span<Vector4> GetJoints(in SkinPose pose) => _joints.AsSpan(pose.JointOffset * 2, pose.JointCount * 2);

    /// <summary>The reserved scales of a pose; empty for one without scaled joints.</summary>
    public Span<Vector4> GetScales(in SkinPose pose)
    {
        if (pose.ScaleOffset < 0)
        {
            return [];
        }

        return _scales.AsSpan(pose.ScaleOffset, pose.JointCount);
    }

    public bool TryGet(int entity, out SkinPose pose) => _poses.TryGetValue(entity, out pose);
}
