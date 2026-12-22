using System;
using System.Numerics;
using System.Runtime.InteropServices;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Rendering.Skinning;

/// <summary>
/// The palette's joints on the GPU, which skinning reads: its joints, then its scales, then its morph weights, uploaded once for
/// each of the palette's frames into the next buffer of a ring one longer than the frames in flight, so the buffer of the frame
/// before stays readable while every frame that reads it is drawn.
/// </summary>
internal sealed class JointBuffers : IDisposable
{
    /// <summary>No offset, as the shaders' None.</summary>
    public const uint None = uint.MaxValue;

    private const int JointSize = 32;
    private const int ScaleSize = 16;
    private const int MorphSize = 4;

    private readonly GraphicsDevice _device;
    private readonly GpuBuffer?[] _ring;
    private SkinPalette? _palette;
    private int _frame;
    private int _uploads;
    private int _jointBytes;
    private int _scaleBytes;

    public JointBuffers(GraphicsDevice device, int framesInFlight)
    {
        _device = device;
        _ring = new GpuBuffer?[framesInFlight + 1];
    }

    /// <summary>The palette's joints this frame; null when nothing is posed.</summary>
    public GpuBuffer? Current { get; private set; }

    /// <summary>The palette's joints the frame before; null when nothing was posed then or the palette skipped a frame.</summary>
    public GpuBuffer? Previous { get; private set; }

    /// <summary>Uploads the palette's frame, unless it is the frame uploaded last.</summary>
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
        Previous = null;
        if (followsOn)
        {
            Previous = Current;
        }

        Current = null;
        _jointBytes = palette.JointTotal * JointSize;
        _scaleBytes = palette.ScaleTotal * ScaleSize;
        if (palette.JointTotal == 0)
        {
            return;
        }

        int morphBytes = palette.MorphTotal * MorphSize;
        int slot = _uploads % _ring.Length;
        GpuBuffer buffer = Ensure(slot, _jointBytes + _scaleBytes + morphBytes);
        _uploads++;
        if (palette.LentCount > 0)
        {
            WritePoses(palette, buffer);
        }
        else
        {
            ReadOnlySpan<Vector4> joints = new ReadOnlySpan<Vector4>(palette.Joints, 0, palette.JointTotal * 2);
            ReadOnlySpan<byte> jointBytes = MemoryMarshal.AsBytes(joints);
            buffer.Write(jointBytes);
            if (_scaleBytes > 0)
            {
                ReadOnlySpan<Vector4> scales = new ReadOnlySpan<Vector4>(palette.Scales, 0, palette.ScaleTotal);
                ReadOnlySpan<byte> scaleBytes = MemoryMarshal.AsBytes(scales);
                buffer.Write(scaleBytes, _jointBytes);
            }
        }

        if (morphBytes > 0)
        {
            ReadOnlySpan<float> morphs = new ReadOnlySpan<float>(palette.Morphs, 0, palette.MorphTotal);
            ReadOnlySpan<byte> morphWeights = MemoryMarshal.AsBytes(morphs);
            buffer.Write(morphWeights, _jointBytes + _scaleBytes);
        }

        Current = buffer;
    }

    // Pose by pose, where each one's joints and scales are: its room in the palette or its owner's arrays.
    private void WritePoses(SkinPalette palette, GpuBuffer buffer)
    {
        for (int pose = 0; pose < palette.Count; pose++)
        {
            ReadOnlySpan<Vector4> joints = palette.ReadJoints(pose);
            ReadOnlySpan<byte> jointBytes = MemoryMarshal.AsBytes(joints);
            buffer.Write(jointBytes, palette.JointStart[pose] * JointSize);
            int scaleStart = palette.ScaleStart[pose];
            if (scaleStart != SkinPalette.None)
            {
                ReadOnlySpan<Vector4> scales = palette.ReadScales(pose);
                ReadOnlySpan<byte> scaleBytes = MemoryMarshal.AsBytes(scales);
                buffer.Write(scaleBytes, _jointBytes + (scaleStart * ScaleSize));
            }
        }
    }

    /// <summary>Where the pose's joints start in <see cref="Current"/>, in bytes.</summary>
    public static uint GetJointsOffset(SkinPalette palette, int pose)
    {
        return (uint)(palette.JointStart[pose] * JointSize);
    }

    /// <summary>Where the pose's scales start in <see cref="Current"/>, in bytes, or <see cref="None"/>.</summary>
    public uint GetScalesOffset(SkinPalette palette, int pose)
    {
        int start = palette.ScaleStart[pose];
        if (start == SkinPalette.None)
        {
            return None;
        }

        return (uint)(_jointBytes + (start * ScaleSize));
    }

    /// <summary>Where the pose's morph weights start in <see cref="Current"/>, in bytes, or <see cref="None"/>.</summary>
    public uint GetMorphsOffset(SkinPalette palette, int pose)
    {
        int start = palette.MorphStart[pose];
        if (start == SkinPalette.None)
        {
            return None;
        }

        return (uint)(_jointBytes + _scaleBytes + (start * MorphSize));
    }

    public void Dispose()
    {
        for (int slot = 0; slot < _ring.Length; slot++)
        {
            GpuBuffer? buffer = _ring[slot];
            if (buffer != null)
            {
                buffer.Dispose();
            }

            _ring[slot] = null;
        }
    }

    // The ring's buffer at the slot, made again larger when the joints outgrow it; the device releases the old one once the GPU is done with it.
    private GpuBuffer Ensure(int slot, int size)
    {
        GpuBuffer? buffer = _ring[slot];
        if (buffer != null && buffer.Description.Size >= size)
        {
            return buffer;
        }

        if (buffer != null)
        {
            buffer.Dispose();
        }

        int least = Math.Max(size, 256);
        long capacity = (long)BitOperations.RoundUpToPowerOf2((uint)least);
        BufferDescription description = new BufferDescription(capacity, BufferUsage.ShaderRead, MemoryLocation.Upload);
        description.Name = "Joints";
        buffer = _device.CreateBuffer(description);
        _ring[slot] = buffer;
        return buffer;
    }
}
