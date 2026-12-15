using System;
using System.Numerics;
using System.Runtime.InteropServices;

using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Poses;

/// <summary>
/// Blends and combines whole poses run by run, as many joints at once as the SIMD lanes hold. Rotations blend as normalised
/// linear interpolation the short way round; translations, scales and channels blend linearly. An output may be one of the inputs.
/// </summary>
public static class PoseMath
{
    /// <summary>Blends from one pose toward another by <paramref name="weight"/>: 0 gives the first, 1 the second.</summary>
    public static void Blend(PoseBuffer from, PoseBuffer to, float weight, PoseBuffer output)
    {
        BlendJoints(from, to, weight, [], output);
        BlendChannels(from, to, weight, output);
    }

    /// <summary>
    /// Blends toward the second pose by <paramref name="weight"/> times each joint's weight in <paramref name="mask"/> (padded to
    /// the pose's stride); joints the mask leaves out keep the first pose. Channels blend by the weight alone.
    /// </summary>
    public static void BlendMasked(PoseBuffer from, PoseBuffer to, float weight, ReadOnlySpan<float> mask, PoseBuffer output)
    {
        BlendJoints(from, to, weight, mask, output);
        BlendChannels(from, to, weight, output);
    }

    /// <summary>The difference that takes <paramref name="reference"/> to <paramref name="pose"/>: the reference's inverse times the pose.</summary>
    public static void MakeAdditive(PoseBuffer pose, PoseBuffer reference, PoseBuffer output)
    {
        Span<Vector<float>> px = Vectors(pose.RotationX);
        Span<Vector<float>> py = Vectors(pose.RotationY);
        Span<Vector<float>> pz = Vectors(pose.RotationZ);
        Span<Vector<float>> pw = Vectors(pose.RotationW);
        Span<Vector<float>> rx = Vectors(reference.RotationX);
        Span<Vector<float>> ry = Vectors(reference.RotationY);
        Span<Vector<float>> rz = Vectors(reference.RotationZ);
        Span<Vector<float>> rw = Vectors(reference.RotationW);
        Span<Vector<float>> ox = Vectors(output.RotationX);
        Span<Vector<float>> oy = Vectors(output.RotationY);
        Span<Vector<float>> oz = Vectors(output.RotationZ);
        Span<Vector<float>> ow = Vectors(output.RotationW);
        for (int index = 0; index < ox.Length; index++)
        {
            Multiply(-rx[index], -ry[index], -rz[index], rw[index], px[index], py[index], pz[index], pw[index], out ox[index], out oy[index], out oz[index], out ow[index]);
        }

        Subtract(pose.TranslationX, reference.TranslationX, output.TranslationX);
        Subtract(pose.TranslationY, reference.TranslationY, output.TranslationY);
        Subtract(pose.TranslationZ, reference.TranslationZ, output.TranslationZ);
        Divide(pose.ScaleX, reference.ScaleX, output.ScaleX);
        Divide(pose.ScaleY, reference.ScaleY, output.ScaleY);
        Divide(pose.ScaleZ, reference.ScaleZ, output.ScaleZ);
        Subtract(pose.Channels, reference.Channels, output.Channels);
    }

    /// <summary>
    /// Adds a difference made by <see cref="MakeAdditive"/> on top of a pose, by <paramref name="weight"/> times each joint's
    /// weight in <paramref name="mask"/>, or by the weight alone for an empty mask.
    /// </summary>
    public static void AddAdditive(PoseBuffer pose, PoseBuffer additive, float weight, ReadOnlySpan<float> mask, PoseBuffer output)
    {
        Span<Vector<float>> px = Vectors(pose.RotationX);
        Span<Vector<float>> py = Vectors(pose.RotationY);
        Span<Vector<float>> pz = Vectors(pose.RotationZ);
        Span<Vector<float>> pw = Vectors(pose.RotationW);
        Span<Vector<float>> dx = Vectors(additive.RotationX);
        Span<Vector<float>> dy = Vectors(additive.RotationY);
        Span<Vector<float>> dz = Vectors(additive.RotationZ);
        Span<Vector<float>> dw = Vectors(additive.RotationW);
        Span<Vector<float>> ox = Vectors(output.RotationX);
        Span<Vector<float>> oy = Vectors(output.RotationY);
        Span<Vector<float>> oz = Vectors(output.RotationZ);
        Span<Vector<float>> ow = Vectors(output.RotationW);
        ReadOnlySpan<Vector<float>> weights = Vectors(mask);
        Vector<float> all = new Vector<float>(weight);
        for (int index = 0; index < ox.Length; index++)
        {
            Vector<float> amount = weights.IsEmpty ? all : all * weights[index];
            Vector<int> flipped = Vector.LessThan(dw[index], Vector<float>.Zero);
            Vector<float> signed = Vector.ConditionalSelect(flipped, -amount, amount);
            Vector<float> x = dx[index] * signed;
            Vector<float> y = dy[index] * signed;
            Vector<float> z = dz[index] * signed;
            Vector<float> w = (Vector<float>.One - amount) + (dw[index] * signed);
            Vector<float> inverse = InverseLength(x, y, z, w);
            Multiply(px[index], py[index], pz[index], pw[index], x * inverse, y * inverse, z * inverse, w * inverse, out ox[index], out oy[index], out oz[index], out ow[index]);
        }

        AddScaled(pose.TranslationX, additive.TranslationX, weight, mask, output.TranslationX);
        AddScaled(pose.TranslationY, additive.TranslationY, weight, mask, output.TranslationY);
        AddScaled(pose.TranslationZ, additive.TranslationZ, weight, mask, output.TranslationZ);
        MultiplyScaled(pose.ScaleX, additive.ScaleX, weight, mask, output.ScaleX);
        MultiplyScaled(pose.ScaleY, additive.ScaleY, weight, mask, output.ScaleY);
        MultiplyScaled(pose.ScaleZ, additive.ScaleZ, weight, mask, output.ScaleZ);
        AddScaled(pose.Channels, additive.Channels, weight, [], output.Channels);
    }

    /// <summary>Writes the pose times <paramref name="weight"/> into <paramref name="output"/>, every run, as the start of a weighted sum.</summary>
    public static void Weigh(PoseBuffer pose, float weight, PoseBuffer output)
    {
        Span<Vector<float>> values = Vectors(pose.Data);
        Span<Vector<float>> o = Vectors(output.Data);
        Vector<float> amount = new Vector<float>(weight);
        for (int index = 0; index < o.Length; index++)
        {
            o[index] = values[index] * amount;
        }
    }

    /// <summary>
    /// Adds the pose times <paramref name="weight"/> to a weighted sum begun by <see cref="Weigh"/>, each rotation turned the short
    /// way round to the sum so far; <see cref="NormalizeRotations"/> finishes the sum.
    /// </summary>
    public static void Accumulate(PoseBuffer sum, PoseBuffer pose, float weight)
    {
        Span<Vector<float>> sx = Vectors(sum.RotationX);
        Span<Vector<float>> sy = Vectors(sum.RotationY);
        Span<Vector<float>> sz = Vectors(sum.RotationZ);
        Span<Vector<float>> sw = Vectors(sum.RotationW);
        Span<Vector<float>> px = Vectors(pose.RotationX);
        Span<Vector<float>> py = Vectors(pose.RotationY);
        Span<Vector<float>> pz = Vectors(pose.RotationZ);
        Span<Vector<float>> pw = Vectors(pose.RotationW);
        Vector<float> amount = new Vector<float>(weight);
        for (int index = 0; index < sx.Length; index++)
        {
            Vector<float> dot = (sx[index] * px[index]) + (sy[index] * py[index]) + (sz[index] * pz[index]) + (sw[index] * pw[index]);
            Vector<int> flipped = Vector.LessThan(dot, Vector<float>.Zero);
            Vector<float> signed = Vector.ConditionalSelect(flipped, -amount, amount);
            sx[index] += px[index] * signed;
            sy[index] += py[index] * signed;
            sz[index] += pz[index] * signed;
            sw[index] += pw[index] * signed;
        }

        AddScaled(sum.TranslationX, pose.TranslationX, weight, [], sum.TranslationX);
        AddScaled(sum.TranslationY, pose.TranslationY, weight, [], sum.TranslationY);
        AddScaled(sum.TranslationZ, pose.TranslationZ, weight, [], sum.TranslationZ);
        AddScaled(sum.ScaleX, pose.ScaleX, weight, [], sum.ScaleX);
        AddScaled(sum.ScaleY, pose.ScaleY, weight, [], sum.ScaleY);
        AddScaled(sum.ScaleZ, pose.ScaleZ, weight, [], sum.ScaleZ);
        AddScaled(sum.Channels, pose.Channels, weight, [], sum.Channels);
    }

    /// <summary>Makes every rotation of the pose whole again; one that summed to nothing becomes the identity.</summary>
    public static void NormalizeRotations(PoseBuffer pose)
    {
        Span<Vector<float>> x = Vectors(pose.RotationX);
        Span<Vector<float>> y = Vectors(pose.RotationY);
        Span<Vector<float>> z = Vectors(pose.RotationZ);
        Span<Vector<float>> w = Vectors(pose.RotationW);
        Vector<float> tiny = new Vector<float>(1e-12f);
        for (int index = 0; index < x.Length; index++)
        {
            Vector<float> squared = (x[index] * x[index]) + (y[index] * y[index]) + (z[index] * z[index]) + (w[index] * w[index]);
            Vector<int> empty = Vector.LessThan(squared, tiny);
            Vector<float> safe = Vector.ConditionalSelect(empty, Vector<float>.One, squared);
            Vector<float> inverse = Vector<float>.One / Vector.SquareRoot(safe);
            x[index] = Vector.ConditionalSelect(empty, Vector<float>.Zero, x[index] * inverse);
            y[index] = Vector.ConditionalSelect(empty, Vector<float>.Zero, y[index] * inverse);
            z[index] = Vector.ConditionalSelect(empty, Vector<float>.Zero, z[index] * inverse);
            w[index] = Vector.ConditionalSelect(empty, Vector<float>.One, w[index] * inverse);
        }
    }

    /// <summary>Places every joint in the skeleton's space through its parents, parents first.</summary>
    public static void ToModel(PoseBuffer local, ReadOnlySpan<int> parents, Span<JointTransform> model)
    {
        Span<float> rx = local.RotationX;
        Span<float> ry = local.RotationY;
        Span<float> rz = local.RotationZ;
        Span<float> rw = local.RotationW;
        Span<float> tx = local.TranslationX;
        Span<float> ty = local.TranslationY;
        Span<float> tz = local.TranslationZ;
        Span<float> sx = local.ScaleX;
        Span<float> sy = local.ScaleY;
        Span<float> sz = local.ScaleZ;
        for (int joint = 0; joint < local.JointCount; joint++)
        {
            Quaternion rotation = new Quaternion(rx[joint], ry[joint], rz[joint], rw[joint]);
            Vector3 translation = new Vector3(tx[joint], ty[joint], tz[joint]);
            Vector3 scale = new Vector3(sx[joint], sy[joint], sz[joint]);
            JointTransform transform = new JointTransform(rotation, translation, scale);
            int parent = parents[joint];
            if (parent < 0)
            {
                model[joint] = transform;
            }
            else
            {
                model[joint] = JointTransform.Combine(model[parent], transform);
            }
        }
    }

    private static void BlendJoints(PoseBuffer from, PoseBuffer to, float weight, ReadOnlySpan<float> mask, PoseBuffer output)
    {
        Span<Vector<float>> ax = Vectors(from.RotationX);
        Span<Vector<float>> ay = Vectors(from.RotationY);
        Span<Vector<float>> az = Vectors(from.RotationZ);
        Span<Vector<float>> aw = Vectors(from.RotationW);
        Span<Vector<float>> bx = Vectors(to.RotationX);
        Span<Vector<float>> by = Vectors(to.RotationY);
        Span<Vector<float>> bz = Vectors(to.RotationZ);
        Span<Vector<float>> bw = Vectors(to.RotationW);
        Span<Vector<float>> ox = Vectors(output.RotationX);
        Span<Vector<float>> oy = Vectors(output.RotationY);
        Span<Vector<float>> oz = Vectors(output.RotationZ);
        Span<Vector<float>> ow = Vectors(output.RotationW);
        ReadOnlySpan<Vector<float>> weights = Vectors(mask);
        Vector<float> all = new Vector<float>(weight);
        for (int index = 0; index < ox.Length; index++)
        {
            Vector<float> amount = weights.IsEmpty ? all : all * weights[index];
            Vector<float> keep = Vector<float>.One - amount;
            Vector<float> dot = (ax[index] * bx[index]) + (ay[index] * by[index]) + (az[index] * bz[index]) + (aw[index] * bw[index]);
            Vector<int> flipped = Vector.LessThan(dot, Vector<float>.Zero);
            Vector<float> signed = Vector.ConditionalSelect(flipped, -amount, amount);
            Vector<float> x = (ax[index] * keep) + (bx[index] * signed);
            Vector<float> y = (ay[index] * keep) + (by[index] * signed);
            Vector<float> z = (az[index] * keep) + (bz[index] * signed);
            Vector<float> w = (aw[index] * keep) + (bw[index] * signed);
            Vector<float> inverse = InverseLength(x, y, z, w);
            ox[index] = x * inverse;
            oy[index] = y * inverse;
            oz[index] = z * inverse;
            ow[index] = w * inverse;
        }

        Lerp(from.TranslationX, to.TranslationX, weight, mask, output.TranslationX);
        Lerp(from.TranslationY, to.TranslationY, weight, mask, output.TranslationY);
        Lerp(from.TranslationZ, to.TranslationZ, weight, mask, output.TranslationZ);
        Lerp(from.ScaleX, to.ScaleX, weight, mask, output.ScaleX);
        Lerp(from.ScaleY, to.ScaleY, weight, mask, output.ScaleY);
        Lerp(from.ScaleZ, to.ScaleZ, weight, mask, output.ScaleZ);
    }

    private static void BlendChannels(PoseBuffer from, PoseBuffer to, float weight, PoseBuffer output)
    {
        Lerp(from.Channels, to.Channels, weight, [], output.Channels);
    }

    private static void Lerp(Span<float> from, Span<float> to, float weight, ReadOnlySpan<float> mask, Span<float> output)
    {
        Span<Vector<float>> a = Vectors(from);
        Span<Vector<float>> b = Vectors(to);
        Span<Vector<float>> o = Vectors(output);
        ReadOnlySpan<Vector<float>> weights = Vectors(mask);
        Vector<float> all = new Vector<float>(weight);
        for (int index = 0; index < o.Length; index++)
        {
            Vector<float> amount = weights.IsEmpty ? all : all * weights[index];
            o[index] = a[index] + ((b[index] - a[index]) * amount);
        }
    }

    private static void AddScaled(Span<float> values, Span<float> added, float weight, ReadOnlySpan<float> mask, Span<float> output)
    {
        Span<Vector<float>> a = Vectors(values);
        Span<Vector<float>> b = Vectors(added);
        Span<Vector<float>> o = Vectors(output);
        ReadOnlySpan<Vector<float>> weights = Vectors(mask);
        Vector<float> all = new Vector<float>(weight);
        for (int index = 0; index < o.Length; index++)
        {
            Vector<float> amount = weights.IsEmpty ? all : all * weights[index];
            o[index] = a[index] + (b[index] * amount);
        }
    }

    private static void MultiplyScaled(Span<float> values, Span<float> factors, float weight, ReadOnlySpan<float> mask, Span<float> output)
    {
        Span<Vector<float>> a = Vectors(values);
        Span<Vector<float>> b = Vectors(factors);
        Span<Vector<float>> o = Vectors(output);
        ReadOnlySpan<Vector<float>> weights = Vectors(mask);
        Vector<float> all = new Vector<float>(weight);
        for (int index = 0; index < o.Length; index++)
        {
            Vector<float> amount = weights.IsEmpty ? all : all * weights[index];
            Vector<float> factor = Vector<float>.One + ((b[index] - Vector<float>.One) * amount);
            o[index] = a[index] * factor;
        }
    }

    private static void Subtract(Span<float> values, Span<float> subtracted, Span<float> output)
    {
        Span<Vector<float>> a = Vectors(values);
        Span<Vector<float>> b = Vectors(subtracted);
        Span<Vector<float>> o = Vectors(output);
        for (int index = 0; index < o.Length; index++)
        {
            o[index] = a[index] - b[index];
        }
    }

    /// <summary>Divides, taking a zero divisor as 1 so a collapsed joint makes no difference.</summary>
    private static void Divide(Span<float> values, Span<float> divisors, Span<float> output)
    {
        Span<Vector<float>> a = Vectors(values);
        Span<Vector<float>> b = Vectors(divisors);
        Span<Vector<float>> o = Vectors(output);
        for (int index = 0; index < o.Length; index++)
        {
            Vector<int> zero = Vector.Equals(b[index], Vector<float>.Zero);
            Vector<float> divisor = Vector.ConditionalSelect(zero, Vector<float>.One, b[index]);
            o[index] = a[index] / divisor;
        }
    }

    /// <summary>The Hamilton product of two quaternions lane by lane, as <see cref="Quaternion.Multiply(Quaternion, Quaternion)"/>.</summary>
    private static void Multiply(
        Vector<float> ax, Vector<float> ay, Vector<float> az, Vector<float> aw,
        Vector<float> bx, Vector<float> by, Vector<float> bz, Vector<float> bw,
        out Vector<float> x, out Vector<float> y, out Vector<float> z, out Vector<float> w)
    {
        x = (aw * bx) + (ax * bw) + (ay * bz) - (az * by);
        y = (aw * by) - (ax * bz) + (ay * bw) + (az * bx);
        z = (aw * bz) + (ax * by) - (ay * bx) + (az * bw);
        w = (aw * bw) - (ax * bx) - (ay * by) - (az * bz);
    }

    private static Vector<float> InverseLength(Vector<float> x, Vector<float> y, Vector<float> z, Vector<float> w)
    {
        Vector<float> squared = (x * x) + (y * y) + (z * z) + (w * w);
        return Vector<float>.One / Vector.SquareRoot(squared);
    }

    private static Span<Vector<float>> Vectors(Span<float> values)
    {
        return MemoryMarshal.Cast<float, Vector<float>>(values);
    }

    private static ReadOnlySpan<Vector<float>> Vectors(ReadOnlySpan<float> values)
    {
        return MemoryMarshal.Cast<float, Vector<float>>(values);
    }
}
