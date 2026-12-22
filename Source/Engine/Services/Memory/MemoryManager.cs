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
/// The engine's side of the bargain with the garbage collector: it hands out memory the collector never sees (native buffers
/// counted by tag), makes it collect where a pause cannot be seen, and holds it off from then on.
/// <see cref="EndFrame"/> runs on the main thread.
/// </summary>
public sealed unsafe class MemoryManager : IDisposable
{
    /// <summary>Every native buffer starts on a cache line.</summary>
    private const nuint Alignment = 64;

    private readonly LogCategory _log;
    private readonly long _playBudget;
    private TagLongs _nativeBytes;
    private TagInts _nativeCounts;
    private bool _held;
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
        _threadAllocated = GC.GetAllocatedBytesForCurrentThread();
    }

    /// <summary>Whether the collector is held off now; false again once the play budget ran out.</summary>
    public bool IsCollectorHeld => _held;

    /// <summary>Managed bytes the main thread allocated in the last frame.</summary>
    public long FrameAllocatedBytes => _frameAllocated;

    /// <summary>A cleared native buffer, counted under its tag until it is freed. The system clears a large one a page at a time as it is first touched, so taking it costs nothing yet.</summary>
    public NativeBuffer<T> Allocate<T>(int count, MemoryTagType tag)
        where T : unmanaged
    {
        nuint size = SizeOf<T>(count);
        void* block = NativeMemory.AllocZeroed(size);
        return Track<T>(block, count, tag);
    }

    /// <summary>A native buffer holding whatever was there, for memory that is filled at once, such as from a file.</summary>
    public NativeBuffer<T> AllocateUncleared<T>(int count, MemoryTagType tag)
        where T : unmanaged
    {
        nuint size = SizeOf<T>(count);
        void* block = NativeMemory.Alloc(size);
        return Track<T>(block, count, tag);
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
        void* block = ((void**)buffer.Pointer)[-1];
        NativeMemory.Free(block);
        buffer = default;
    }

    /// <summary>
    /// Collects all there is, compacting, then holds the collector off: no collection runs until the play budget is used up. For where
    /// the pause cannot be seen, such as after a level has loaded; asked again while it holds, it collects and starts the budget anew.
    /// False when the runtime refuses to hold.
    /// </summary>
    public bool HoldCollector()
    {
        ReleaseCollector();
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

        statistics.NativeBytes = native;
        statistics.FrameAllocatedBytes = _frameAllocated;
        statistics.Gen0Collections = GC.CollectionCount(0);
        statistics.Gen1Collections = GC.CollectionCount(1);
        statistics.Gen2Collections = GC.CollectionCount(2);
        statistics.CollectionsWhileHeld = _collectionsWhileHeld;
        statistics.PauseTotal = GC.GetTotalPauseDuration();
    }

    /// <summary>Counts the frame's allocations and collections; on the main thread.</summary>
    public void EndFrame()
    {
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
            _log.Write(LogLevel.Warning, "The play budget ran out and the collector ran; it runs as usual until the collector is held again.");
        }
    }

    /// <summary>Lets the collector run, and logs every native buffer never given back, by tag.</summary>
    public void Dispose()
    {
        ReleaseCollector();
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

    /// <summary>The block a buffer is taken from: its items, and room to start them on a cache line with the block's own address before them.</summary>
    private static nuint SizeOf<T>(int count)
        where T : unmanaged
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return ((nuint)count * (nuint)sizeof(T)) + Alignment;
    }

    /// <summary>The buffer within a block: at the next cache line that leaves room for the block's address, which <see cref="Free"/> reads back.</summary>
    private NativeBuffer<T> Track<T>(void* block, int count, MemoryTagType tag)
        where T : unmanaged
    {
        nuint aligned = ((nuint)block + Alignment) & ~(Alignment - 1);
        void** items = (void**)aligned;
        items[-1] = block;
        Interlocked.Add(ref _nativeBytes[(int)tag], (long)count * sizeof(T));
        Interlocked.Increment(ref _nativeCounts[(int)tag]);
#if DEBUG
        lock (_live)
        {
            _live.Add((nint)items);
        }
#endif
        return new NativeBuffer<T>((T*)items, count, tag);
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
            case MemoryTagType.Resources:
                return "Resources";
            case MemoryTagType.Meshes:
                return "Meshes";
            case MemoryTagType.Textures:
                return "Textures";
            case MemoryTagType.Sound:
                return "Sound";
            default:
                return "Other";
        }
    }
}
