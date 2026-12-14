using System.Numerics;
using System.Runtime.InteropServices;

using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Devices;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// The frame's joints on the GPU, which skinning and instanced skins read: the palette's joints, its scales, then its morph
/// weights, uploaded once
/// for each of the palette's frames into the next buffer of a ring one longer than the frames in flight, so the buffer of the
/// palette's frame before stays readable while every frame that reads it is drawn. Remembers where the poses it was asked about
/// were, so their joints of the frame before can be found for their motion.
/// </summary>
internal sealed class JointBuffers(IGraphicsDevice device) : IDisposable
{
    /// <summary>No offset, as the shaders' None.</summary>
    public const uint None = uint.MaxValue;

    private const int JointSize = 32;
    private const int ScaleSize = 16;
    private const int MorphSize = 4;

    private readonly IBuffer?[] _ring = new IBuffer?[SceneRenderer.MaxFramesInFlight + 1];
    private Dictionary<int, SkinOffsets> _placed = [];
    private Dictionary<int, SkinOffsets> _placedBefore = [];
    private SkinPalette? _palette;
    private int _frame;
    private int _uploads;
    private int _jointBytes;
    private int _scaleBytes;

    /// <summary>The palette's joints this frame; null when nothing is posed.</summary>
    public IBuffer? Current { get; private set; }

    /// <summary>The palette's joints in the frame just before; null when nothing was posed then or the palette skipped a frame.</summary>
    public IBuffer? Previous { get; private set; }

    /// <summary>Uploads the palette's frame, unless this is a second view of the frame uploaded last.</summary>
    public void Upload(SkinPalette palette)
    {
        bool same = ReferenceEquals(palette, _palette);
        if (same && palette.Frame == _frame)
        {
            return;
        }

        bool followsOn = same && palette.Frame == _frame + 1;
        _palette = palette;
        _frame = palette.Frame;
        (_placed, _placedBefore) = (_placedBefore, _placed);
        _placed.Clear();
        Previous = null;
        if (followsOn)
        {
            Previous = Current;
        }
        else
        {
            _placedBefore.Clear();
        }

        ReadOnlySpan<Vector4> joints = palette.Joints;
        ReadOnlySpan<Vector4> scales = palette.Scales;
        ReadOnlySpan<float> morphs = palette.Morphs;
        _jointBytes = joints.Length * 16;
        _scaleBytes = scales.Length * ScaleSize;
        Current = null;
        if (joints.IsEmpty)
        {
            return;
        }

        int morphBytes = morphs.Length * MorphSize;
        IBuffer buffer = Ensure(_uploads % _ring.Length, _jointBytes + _scaleBytes + morphBytes);
        _uploads++;
        buffer.Write(MemoryMarshal.AsBytes(joints));
        if (_scaleBytes > 0)
        {
            buffer.Write(MemoryMarshal.AsBytes(scales), _jointBytes);
        }

        if (morphBytes > 0)
        {
            buffer.Write(MemoryMarshal.AsBytes(morphs), _jointBytes + _scaleBytes);
        }

        Current = buffer;
    }

    /// <summary>Where the entity's pose sits in <see cref="Current"/>, remembered for its motion in the next frame.</summary>
    public SkinOffsets Place(int entity, in SkinPose pose)
    {
        uint scales = None;
        if (pose.ScaleOffset >= 0)
        {
            scales = (uint)(_jointBytes + (pose.ScaleOffset * ScaleSize));
        }

        uint morphs = None;
        if (pose.MorphOffset >= 0)
        {
            morphs = (uint)(_jointBytes + _scaleBytes + (pose.MorphOffset * MorphSize));
        }

        SkinOffsets offsets = new((uint)(pose.JointOffset * JointSize), scales, morphs);
        _placed[entity] = offsets;
        return offsets;
    }

    /// <summary>Where the entity's pose sat in <see cref="Previous"/>; false when it was not placed in the frame before.</summary>
    public bool TryGetPrevious(int entity, out SkinOffsets offsets)
    {
        offsets = default;
        return Previous is not null && _placedBefore.TryGetValue(entity, out offsets);
    }

    public void Dispose()
    {
        foreach (IBuffer? buffer in _ring)
        {
            buffer?.Dispose();
        }
    }

    // The ring's buffer at the index, made again larger when the joints outgrow it; the device releases the old one once the GPU is done with it.
    private IBuffer Ensure(int index, int size)
    {
        IBuffer? buffer = _ring[index];
        if (buffer is not null && buffer.Description.Size >= size)
        {
            return buffer;
        }

        buffer?.Dispose();
        int least = Math.Max(size, 16);
        long capacity = (long)BitOperations.RoundUpToPowerOf2((uint)least);
        BufferDescription description = new(capacity, BufferUsage.ShaderRead, MemoryLocation.Upload) { Name = $"Joints {index}" };
        buffer = device.CreateBuffer(description);
        _ring[index] = buffer;
        return buffer;
    }
}
