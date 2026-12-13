using System;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>Grows the arrays of the scene's tables, keeping what they hold.</summary>
internal static class TableArrays
{
    /// <summary>The capacity to grow to for <paramref name="needed"/> rows: twice the old, or more if that is short.</summary>
    public static int Grown(int capacity, int needed)
    {
        int grown = Math.Max(capacity * 2, 16);
        return Math.Max(grown, needed);
    }

    public static void Resize<T>(ref T[] array, int capacity)
    {
        if (array.Length < capacity)
        {
            Array.Resize(ref array, capacity);
        }
    }

    /// <summary>Copies the first <paramref name="count"/> items of <paramref name="source"/> into <paramref name="destination"/>, growing it if it is short.</summary>
    public static void Copy<T>(T[] source, ref T[] destination, int count)
    {
        Resize(ref destination, count);
        Array.Copy(source, destination, count);
    }
}
