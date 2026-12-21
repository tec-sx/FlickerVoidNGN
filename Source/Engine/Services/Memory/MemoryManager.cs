using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Services.Memory;

/// <summary>
/// The engine's side of the bargain with the garbage collector: it hands out memory the collector never sees (the frame arena, native
/// buffers counted by tag), holds the collector off while a level is played, and makes it collect where a pause cannot be seen.
/// <see cref="EndFrame"/> runs on the main thread.
/// </summary>
public sealed unsafe class MemoryManager : IDisposable
{
    /// <summary>Memory that lasts until the frame ends.</summary>
    public readonly ArenaAllocator Frame;

    private readonly LogCategory _log;
    private readonly long _playBudget;
    private TagLongs _nativeBytes;
    private TagInts _nativeCounts;
    private bool _held;
    private bool _budgetLow;
    private long _allocatedAtHold;
    private int _collectionsAtHold;
    private int _collectionsWhileHeld;
    private long _threadAllocated;
    private long _frameAllocated;
#if DEBUG
    private readonly HashSet<nint> _live = new HashSet<nint>();
#endif

    public MemoryManager(MemoryOptions options, LogCategory log)
    {
        _log = log;
        _playBudget = options.PlayBudgetBytes;
        Frame = new ArenaAllocator(options.FrameArenaBytes);
        _threadAllocated = GC.GetAllocatedBytesForCurrentThread();
    }

    /// <summary>Whether the collector is held off now; false again once the play budget ran out.</summary>
    public bool IsCollectorHeld => _held;

    /// <summary>Three quarters of the play budget are used: time for Framework to find a place for the next collection.</summary>
    public bool IsBudgetLow => _budgetLow;

    /// <summary>Managed bytes the main thread allocated in the last frame.</summary>
    public long FrameAllocatedBytes => _frameAllocated;

    /// <summary>A cleared native buffer, counted under its tag until it is freed.</summary>
    public NativeBuffer<T> Allocate<T>(int count, MemoryTagType tag)
        where T : unmanaged
    {
        NativeBuffer<T> buffer = AllocateUncleared<T>(count, tag);
        NativeMemory.Clear(buffer.Pointer, (nuint)buffer.ByteLength);
        return buffer;
    }

    /// <summary>A native buffer holding whatever was there, for memory that is filled at once, such as from a file.</summary>
    public NativeBuffer<T> AllocateUncleared<T>(int count, MemoryTagType tag)
        where T : unmanaged
    {
        long bytes = (long)count * sizeof(T);
        T* pointer = (T*)NativeMemory.AlignedAlloc((nuint)Math.Max(bytes, 1), 64);
        Interlocked.Add(ref _nativeBytes[(int)tag], bytes);
        Interlocked.Increment(ref _nativeCounts[(int)tag]);
#if DEBUG
        lock (_live)
        {
            _live.Add((nint)pointer);
        }
#endif
        return new NativeBuffer<T>(pointer, count, tag);
    }

    /// <summary>
    /// Gives a buffer back and leaves the caller's copy empty. Another copy of the struct still points at the freed memory:
    /// development builds throw when one is freed again.
    /// </summary>
    public void Free<T>(ref NativeBuffer<T> buffer)
        where T : unmanaged
    {
        if (buffer.IsEmpty)
        {
            return;
        }

#if DEBUG
        bool live;
        lock (_live)
        {
            live = _live.Remove((nint)buffer.Pointer);
        }

        if (!live)
        {
            throw new InvalidOperationException("A native buffer is freed twice, or was not from this Memory Manager.");
        }
#endif

        Interlocked.Add(ref _nativeBytes[(int)buffer.Tag], -buffer.ByteLength);
        Interlocked.Decrement(ref _nativeCounts[(int)buffer.Tag]);
        NativeMemory.AlignedFree(buffer.Pointer);
        buffer = default;
    }

    /// <summary>A full, compacting collection, for where a pause cannot be seen: after a level has loaded, behind a fade.</summary>
    public void CollectNow()
    {
        bool wasHeld = _held;
        if (wasHeld)
        {
            ReleaseCollector();
        }

        Collect();
        if (wasHeld)
        {
            StartHold();
        }
    }

    /// <summary>
    /// Collects as <see cref="CollectNow"/> does, then holds the collector off: no collection runs until the play budget is used up.
    /// False when the runtime refuses.
    /// </summary>
    public bool HoldCollector()
    {
        if (_held)
        {
            return true;
        }

        Collect();
        return StartHold();
    }

    public void ReleaseCollector()
    {
        if (!_held)
        {
            return;
        }

        _held = false;
        _budgetLow = false;
        if (GCSettings.LatencyMode != GCLatencyMode.NoGCRegion)
        {
            return;
        }

        try
        {
            GC.EndNoGCRegion();
        }
        catch (InvalidOperationException)
        {
            // A collection ended the region first; EndFrame has counted it.
        }
    }

    public void GetStatistics(ref MemoryStatistics statistics)
    {
        statistics.ManagedBytes = GC.GetTotalMemory(false);
        long native = 0;
        for (int tag = 0; tag < MemoryTags.Count; tag++)
        {
            long bytes = Volatile.Read(ref _nativeBytes[tag]);
            statistics.NativeBytesByTag[tag] = bytes;
            statistics.NativeCountByTag[tag] = Volatile.Read(ref _nativeCounts[tag]);
            native += bytes;
        }

        statistics.NativeBytes = native + Frame.Capacity;
        statistics.ArenaBytes = Frame.Used;
        statistics.ArenaPeakBytes = Frame.Peak;
        statistics.FrameAllocatedBytes = _frameAllocated;
        statistics.Gen0Collections = GC.CollectionCount(0);
        statistics.Gen1Collections = GC.CollectionCount(1);
        statistics.Gen2Collections = GC.CollectionCount(2);
        statistics.CollectionsWhileHeld = _collectionsWhileHeld;
        statistics.PauseTotal = GC.GetTotalPauseDuration();
    }

    /// <summary>Empties the frame arena and counts the frame's allocations and collections; on the main thread.</summary>
    public void EndFrame()
    {
        Frame.Reset();
        if (Frame.LastGrowth > 0 && _log.IsOn(LogLevel.Warning))
        {
            Span<char> buffer = stackalloc char[96];
            LogText text = new LogText(buffer);
            text.Append("The frame arena grew to ");
            text.Append(Frame.Capacity);
            text.Append(" bytes.");
            _log.Write(LogLevel.Warning, text.AsSpan());
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread();
        _frameAllocated = allocated - _threadAllocated;
        _threadAllocated = allocated;
        if (!_held)
        {
            return;
        }

        int collections = GC.CollectionCount(0);
        if (collections != _collectionsAtHold || GCSettings.LatencyMode != GCLatencyMode.NoGCRegion)
        {
            _collectionsWhileHeld += Math.Max(collections - _collectionsAtHold, 1);
            _held = false;
            _budgetLow = false;
            _log.Write(LogLevel.Warning, "The play budget ran out and the collector ran; it runs as usual until the collector is held again.");
            return;
        }

        long used = GC.GetTotalAllocatedBytes(false) - _allocatedAtHold;
        _budgetLow = used >= (_playBudget / 4) * 3;
    }

    /// <summary>Frees the arena, lets the collector run, and logs every native buffer never given back, by tag.</summary>
    public void Dispose()
    {
        ReleaseCollector();
        Frame.Release();
        for (int tag = 0; tag < MemoryTags.Count; tag++)
        {
            int count = _nativeCounts[tag];
            if (count == 0)
            {
                continue;
            }

            MemoryTagType type = (MemoryTagType)tag;
            string message = string.Format(CultureInfo.InvariantCulture, "{0} native buffers of {1} were never given back ({2} bytes).", count, GetTagName(type), _nativeBytes[tag]);
            _log.Write(LogLevel.Warning, message);
        }
    }

    private bool StartHold()
    {
        bool started;
        try
        {
#pragma warning disable RS0030 // The one place the engine holds the collector.
            started = GC.TryStartNoGCRegion(_playBudget, true);
#pragma warning restore RS0030
        }
        catch (ArgumentOutOfRangeException)
        {
            started = false;
        }
        catch (InvalidOperationException)
        {
            started = false;
        }

        if (!started)
        {
            _log.Write(LogLevel.Warning, "The runtime refused to hold the collector off for the play budget.");
            return false;
        }

        _held = true;
        _budgetLow = false;
        _allocatedAtHold = GC.GetTotalAllocatedBytes(false);
        _collectionsAtHold = GC.CollectionCount(0);
        return true;
    }

    private static void Collect()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
#pragma warning disable RS0030 // The one place the engine collects.
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);
#pragma warning restore RS0030
    }

    private static string GetTagName(MemoryTagType tag)
    {
        switch (tag)
        {
            case MemoryTagType.Frame:
                return "Frame";
            case MemoryTagType.Resources:
                return "Resources";
            case MemoryTagType.Meshes:
                return "Meshes";
            case MemoryTagType.Textures:
                return "Textures";
            case MemoryTagType.FrameData:
                return "FrameData";
            case MemoryTagType.Sound:
                return "Sound";
            case MemoryTagType.Jobs:
                return "Jobs";
            default:
                return "Other";
        }
    }
}
