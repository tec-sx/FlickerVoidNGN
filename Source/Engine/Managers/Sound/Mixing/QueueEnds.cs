using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Sound.Mixing;

/// <summary>The two ends of a <see cref="OneToOneQueue{T}"/>, each on a cache line of its own, so the two threads never fight over one line.</summary>
[StructLayout(LayoutKind.Explicit, Size = 192)]
internal struct QueueEnds
{
    [FieldOffset(64)]
    public long Head;

    [FieldOffset(128)]
    public long Tail;
}
