using System;

namespace Straylight.Engine.Services.Memory;

/// <summary>The counts the debug page shows. The caller keeps one and has the Memory Manager fill it; nothing is allocated.</summary>
public struct MemoryStatistics
{
    /// <summary>Managed bytes the collector holds now.</summary>
    public long ManagedBytes;
    public long NativeBytes;
    public long ArenaBytes;
    public long ArenaPeakBytes;
    public long FrameAllocatedBytes;

    /// <summary>Collections since the start; a collection of an older generation counts in the younger ones too.</summary>
    public int Gen0Collections;
    public int Gen1Collections;
    public int Gen2Collections;

    /// <summary>Collections that ran while the collector was held off: each a pause in play. It should stay 0.</summary>
    public int CollectionsWhileHeld;
    public TimeSpan PauseTotal;

    internal TagLongs NativeBytesByTag;
    internal TagInts NativeCountByTag;

    public readonly long GetNativeBytes(MemoryTagType tag)
    {
        return NativeBytesByTag[(int)tag];
    }

    public readonly int GetNativeCount(MemoryTagType tag)
    {
        return NativeCountByTag[(int)tag];
    }
}
