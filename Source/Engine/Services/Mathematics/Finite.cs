using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Straylight.Engine.Services.Mathematics;

/// <summary>
/// Whether numbers are finite: the one check every door of the Engine that takes a number from the level above uses. A finite number
/// less itself is 0 and any other is not a number, so a vector or a row is whole when every difference is 0.
/// </summary>
public static class Finite
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Is(float value)
    {
        return float.IsFinite(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Is(Vector2 value)
    {
        Vector2 difference = value - value;
        return difference == Vector2.Zero;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Is(Vector3 value)
    {
        Vector3 difference = value - value;
        return difference == Vector3.Zero;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Is(Vector4 value)
    {
        Vector4 difference = value - value;
        return difference == Vector4.Zero;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Is(Quaternion value)
    {
        Vector4 parts = new Vector4(value.X, value.Y, value.Z, value.W);
        Vector4 difference = parts - parts;
        return difference == Vector4.Zero;
    }

    /// <summary>Whether all sixteen cells are finite: two subtractions and one comparison of eight numbers each.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Is(in Matrix4x4 value)
    {
        ref Matrix4x4 matrix = ref Unsafe.AsRef(in value);
        ref float first = ref Unsafe.As<Matrix4x4, float>(ref matrix);
        Vector256<float> upper = Vector256.LoadUnsafe(ref first);
        Vector256<float> lower = Vector256.LoadUnsafe(ref first, 8);
        Vector256<float> difference = (upper - upper) + (lower - lower);
        return difference == Vector256<float>.Zero;
    }

    /// <summary>Whether every number of the row is finite: one subtraction and one add a vector, with no branch inside the loop.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static bool Is(ReadOnlySpan<float> values)
    {
        ReadOnlySpan<Vector<float>> vectors = MemoryMarshal.Cast<float, Vector<float>>(values);
        Vector<float> sum = Vector<float>.Zero;
        for (int index = 0; index < vectors.Length; index++)
        {
            Vector<float> vector = vectors[index];
            sum += vector - vector;
        }

        float rest = 0;
        int whole = vectors.Length * Vector<float>.Count;
        for (int index = whole; index < values.Length; index++)
        {
            float value = values[index];
            rest += value - value;
        }

        return Vector.EqualsAll(sum, Vector<float>.Zero) && rest == 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Is(ReadOnlySpan<Vector4> values)
    {
        ReadOnlySpan<float> numbers = MemoryMarshal.Cast<Vector4, float>(values);
        return Is(numbers);
    }
}
