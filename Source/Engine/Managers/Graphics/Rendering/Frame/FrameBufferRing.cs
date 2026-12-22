using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Devices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Frame;

/// <summary>One upload buffer per frame in flight, reused that many frames later and grown when the frame's data doesn't fit.</summary>
internal sealed class FrameBufferRing : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly GpuBuffer?[] _frames;
    private readonly BufferUsage _usage;
    private readonly string _name;
    private int _slot;

    public FrameBufferRing(GraphicsDevice device, int framesInFlight, BufferUsage usage, string name)
    {
        _device = device;
        _frames = new GpuBuffer?[framesInFlight];
        _usage = usage;
        _name = name;
    }

    public int Slot
    {
        get { return _slot; }
    }

    /// <summary>Moves to the next slot; call once per frame.</summary>
    public int Advance()
    {
        _slot = (_slot + 1) % _frames.Length;
        return _slot;
    }

    public GpuBuffer Get(int size)
    {
        GpuBuffer? frame = _frames[_slot];
        if (frame != null && frame.Description.Size >= size)
        {
            return frame;
        }

        // The device releases a disposed buffer only after the GPU finishes the work already submitted, which may still read it.
        if (frame != null)
        {
            frame.Dispose();
        }

        int room = Math.Max(size, 256);
        long capacity = (long)BitOperations.RoundUpToPowerOf2((uint)room);
        BufferDescription description = new BufferDescription(capacity, _usage, MemoryLocation.Upload);
        description.Name = _name;
        frame = _device.CreateBuffer(description);
        _frames[_slot] = frame;
        return frame;
    }

    public void Dispose()
    {
        for (int slot = 0; slot < _frames.Length; slot++)
        {
            GpuBuffer? frame = _frames[slot];
            if (frame != null)
            {
                frame.Dispose();
            }

            _frames[slot] = null;
        }
    }
}
