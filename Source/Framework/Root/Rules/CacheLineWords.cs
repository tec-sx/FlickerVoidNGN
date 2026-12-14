using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Straylight.Framework.Rules;

/// <summary>
/// Arrays of 64-bit words whose rows of eight start on a line of the processor's cache, so a row of 512 bits is one line to read rather
/// than two. The array is pinned, so the start found once stays where it is.
/// </summary>
internal static class CacheLineWords
{
    public const int LineWords = 8;

    public static unsafe ulong[] Allocate(int words, out int start)
    {
        ulong[] array = GC.AllocateArray<ulong>(words + LineWords, true);
        nuint address = (nuint)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(array));
        int misalignment = (int)(address & 63);
        start = ((64 - misalignment) & 63) / sizeof(ulong);
        return array;
    }
}
