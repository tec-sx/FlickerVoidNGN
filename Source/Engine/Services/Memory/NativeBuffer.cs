using System.Runtime.CompilerServices;

namespace Straylight.Engine.Services.Memory;

/// <summary>
/// Memory outside the collector, for the GPU, the sound thread, jobs and anything large: a pointer and a length, with no object of its
/// own. The Memory Manager hands it out and takes it back.
/// </summary>
public readonly unsafe struct NativeBuffer<T>
    where T : unmanaged
{
    public readonly T* Pointer;
    public readonly int Length;
    public readonly MemoryTagType Tag;

    internal NativeBuffer(T* pointer, int length, MemoryTagType tag)
    {
        Pointer = pointer;
        Length = length;
        Tag = tag;
    }

    public bool IsEmpty
    {
        get
        {
            return Pointer == null;
        }
    }

    /// <summary>The bytes the buffer holds.</summary>
    public long ByteLength
    {
        get
        {
            return (long)Length * sizeof(T);
        }
    }

    /// <summary>An item; the index is checked in development builds only.</summary>
    public ref T this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
#if DEBUG
            if ((uint)index >= (uint)Length)
            {
                throw new System.IndexOutOfRangeException();
            }
#endif
            return ref Pointer[index];
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public System.Span<T> AsSpan()
    {
        return new System.Span<T>(Pointer, Length);
    }
}
