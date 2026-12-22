using System;

namespace Straylight.Tests;

/// <summary>
/// What a stretch of code allocates on its thread: the least of four runs, as on a busy machine .NET's own count jumps by up to 8 KB
/// now and then, even across a step that only reads the clock, while what the code itself makes, every run makes.
/// </summary>
internal static class Allocations
{
    public static long Least(Action run)
    {
        long least = long.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            run();
            long made = GC.GetAllocatedBytesForCurrentThread() - before;
            least = Math.Min(least, made);
        }

        return least;
    }
}
