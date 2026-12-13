using System.Numerics;

using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// The frame's posed skins: for each posed mesh, by its entity, the transform of every joint of its model's rig, as a dual
/// quaternion (two float4s: the rotation, then half the translation times it), all in one array the renderer uploads once a
/// frame, with a float4 scale per joint beside them for meshes whose joints scale, a weight for each of its model's morphs,
/// whether the pose changed since the frame before, and the box the posed skin stays in, which culls it. Whatever animates meshes, such as the animation module, reserves
/// each mesh's room on one thread, then may fill the reserved rooms on many; a mesh with no room this frame draws in its bind pose.
/// </summary>
public sealed class SkinPalette
{
    private HashSet<int> _seen = [];
    private HashSet<int> _wasSeen = [];
    private bool _drawn;
    private bool _wasDrawn;
    private readonly Dictionary<int, SkinPose> _poses = [];
    private Vector4[] _joints = new Vector4[512];
    private Vector4[] _scales = new Vector4[64];
    private Bounds[] _bounds = new Bounds[64];
    private float[] _morphs = new float[64];
    private int _jointCount;
    private int _scaleCount;
    private int _morphCount;
    private int _poseCount;

    /// <summary>Counts the frames begun, so a renderer can tell a new frame's palette from one it has uploaded.</summary>
    public int Frame { get; private set; }

    public int Count => _poses.Count;

    /// <summary>Every reserved joint, two float4s each, in order.</summary>
    public ReadOnlySpan<Vector4> Joints => _joints.AsSpan(0, _jointCount * 2);

    /// <summary>Every reserved scale, a float4 each, in order.</summary>
    public ReadOnlySpan<Vector4> Scales => _scales.AsSpan(0, _scaleCount);

    /// <summary>Every reserved morph weight, in order.</summary>
    public ReadOnlySpan<float> Morphs => _morphs.AsSpan(0, _morphCount);

    /// <summary>The bytes of the reserved joints, scales and morph weights, which the renderer uploads once a frame.</summary>
    public int Bytes => (_jointCount * 32) + (_scaleCount * 16) + (_morphCount * sizeof(float));

    /// <summary>Tells the palette a view was drawn from it this frame, so the skins it did not see were off screen.</summary>
    public void MarkDrawn() => _drawn = true;

    /// <summary>Tells the palette a view drawn this frame saw the mesh's skin.</summary>
    public void MarkSeen(int entity) => _seen.Add(entity);

    /// <summary>Whether the last frame's views saw the mesh's skin; true when no view was drawn, as nothing then puts it off screen.</summary>
    public bool WasSeen(int entity) => !_wasDrawn || _wasSeen.Contains(entity);

    /// <summary>Starts a frame: no mesh is posed yet, and what the last frame's views saw becomes what was seen.</summary>
    public void Begin()
    {
        (_wasSeen, _seen) = (_seen, _wasSeen);
        _seen.Clear();
        _wasDrawn = _drawn;
        _drawn = false;
        _poses.Clear();
        _jointCount = 0;
        _scaleCount = 0;
        _morphCount = 0;
        _poseCount = 0;
        Frame++;
    }

    /// <summary>
    /// Reserves room for a mesh's joints, their scales when it has scaled joints, and the weights of its model's morphs, cleared.
    /// Reserve every mesh before filling any: a reservation may move the joints already reserved.
    /// </summary>
    public SkinPose Reserve(int entity, int jointCount, bool scaled, bool changed, int morphCount = 0)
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

        if (_poseCount == _bounds.Length)
        {
            Array.Resize(ref _bounds, _poseCount * 2);
        }

        int morphOffset = -1;
        if (morphCount > 0)
        {
            morphOffset = _morphCount;
            int morphs = _morphCount + morphCount;
            if (morphs > _morphs.Length)
            {
                int size = (int)BitOperations.RoundUpToPowerOf2((uint)morphs);
                Array.Resize(ref _morphs, size);
            }

            _morphs.AsSpan(morphOffset, morphCount).Clear();
            _morphCount = morphs;
        }

        SkinPose pose = new(_jointCount, jointCount, scaleOffset, changed, _poseCount) { MorphOffset = morphOffset, MorphCount = morphCount };
        _bounds[_poseCount] = Bounds.Empty;
        _poseCount++;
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

    /// <summary>The reserved morph weights of a pose; empty for one without morphs.</summary>
    public Span<float> GetMorphs(in SkinPose pose)
    {
        if (pose.MorphOffset < 0)
        {
            return [];
        }

        return _morphs.AsSpan(pose.MorphOffset, pose.MorphCount);
    }

    public bool TryGet(int entity, out SkinPose pose) => _poses.TryGetValue(entity, out pose);

    /// <summary>Sets the box, in the mesh's own space, its posed skin stays in; a reserved room may be filled on any thread.</summary>
    public void SetBounds(in SkinPose pose, in Bounds bounds)
    {
        _bounds[pose.Index] = bounds;
    }

    /// <summary>The box, in the mesh's own space, its posed skin stays in this frame; false when it has no room or no box.</summary>
    public bool TryGetBounds(int entity, out Bounds bounds)
    {
        bounds = Bounds.Empty;
        if (!_poses.TryGetValue(entity, out SkinPose pose))
        {
            return false;
        }

        bounds = _bounds[pose.Index];
        return !bounds.IsEmpty;
    }
}
