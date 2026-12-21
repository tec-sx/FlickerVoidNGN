using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Services.Memory;

/// <summary>
/// A block of native memory filled front to back and emptied all at once, at the end of each frame; for the main thread only, which
/// development builds check. Every
/// allocation starts on a 16-byte line, for vectors. A frame that needs more than the block still gets its memory, and the block grows
/// to fit before the next frame.
/// </summary>
public sealed unsafe class ArenaAllocator
{
    private const int Alignment = 16;
    private const long GrowStep = 1024 * 1024;

    private readonly List<IntPtr> _overflow;
    private readonly MainThread _thread = MainThread.Here();
    private byte* _block;
    private long _capacity;
    private long _used;
    private long _overflowBytes;
    private long _peak;
    private long _lastGrowth;

    internal ArenaAllocator(long capacity)
    {
        _capacity = capacity;
        _block = (byte*)NativeMemory.AlignedAlloc((nuint)capacity, 64);
        _overflow = new List<IntPtr>();
    }

    /// <summary>Bytes given out this frame.</summary>
    public long Used
    {
        get
        {
            return _used + _overflowBytes;
        }
    }

    /// <summary>The most bytes any frame used.</summary>
    public long Peak => _peak;

    public long Capacity => _capacity;

    /// <summary>How much the block grew at the last reset; 0 when it did not.</summary>
    internal long LastGrowth => _lastGrowth;

    /// <summary>Memory until the frame ends, holding whatever was there before: write it before reading it.</summary>
    public Span<T> Allocate<T>(int count)
        where T : unmanaged
    {
        _thread.Assert();
        long size = (long)count * sizeof(T);
        long start = (_used + (Alignment - 1)) & ~(long)(Alignment - 1);
        long end = start + size;
        if (end > _capacity)
        {
            return AllocateOverflow<T>(count, size);
        }

        // Made before the arena moves on: a count below 0 throws here and leaves the arena as it was.
        Span<T> memory = new Span<T>(_block + start, count);
        _used = end;
        long total = end + _overflowBytes;
        if (total > _peak)
        {
            _peak = total;
        }

        return memory;
    }

    /// <summary>Memory until the frame ends, cleared to zero.</summary>
    public Span<T> AllocateCleared<T>(int count)
        where T : unmanaged
    {
        Span<T> memory = Allocate<T>(count);
        memory.Clear();
        return memory;
    }

    /// <summary>Empties the arena; when the frame needed more than the block, the block grows to fit first.</summary>
    public void Reset()
    {
        _lastGrowth = 0;
        if (_overflow.Count > 0)
        {
            foreach (IntPtr piece in _overflow)
            {
                NativeMemory.AlignedFree((void*)piece);
            }

            _overflow.Clear();
            long needed = _peak + (_peak / 4);
            long capacity = ((needed + GrowStep - 1) / GrowStep) * GrowStep;
            NativeMemory.AlignedFree(_block);
            _block = (byte*)NativeMemory.AlignedAlloc((nuint)capacity, 64);
            _lastGrowth = capacity - _capacity;
            _capacity = capacity;
        }

        _used = 0;
        _overflowBytes = 0;
    }

    internal void Release()
    {
        foreach (IntPtr piece in _overflow)
        {
            NativeMemory.AlignedFree((void*)piece);
        }

        _overflow.Clear();
        NativeMemory.AlignedFree(_block);
        _block = null;
        _capacity = 0;
    }

    private Span<T> AllocateOverflow<T>(int count, long size)
        where T : unmanaged
    {
        void* piece = NativeMemory.AlignedAlloc((nuint)Math.Max(size, 1), 64);
        _overflow.Add((IntPtr)piece);
        _overflowBytes += size;
        long total = _used + _overflowBytes;
        if (total > _peak)
        {
            _peak = total;
        }

        return new Span<T>(piece, count);
    }
}
