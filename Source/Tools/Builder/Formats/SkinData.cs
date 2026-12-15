using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>
/// The joints that move a skinned part's vertices and how much each counts, as the skinning shaders read them: per vertex,
/// the joints as 16-bit indices into the model's rig, then the weights as 8-bit fractions of 255, strongest first, adding up
/// to 255: 12 bytes for up to 4 joints a vertex, 24 for up to 8. A mixed part also has a byte per vertex choosing between
/// dual quaternion (255) and linear (0) blending.
/// </summary>
public sealed record SkinData(int Influences, byte[] Data)
{
    public const int MostInfluences = 8;

    public SkinMethod Method { get; init; } = SkinMethod.DualQuaternion;

    /// <summary>For a <see cref="SkinMethod.Mixed"/> part, a byte per vertex: 255 blends as dual quaternions, 0 linearly.</summary>
    public byte[]? Blends { get; init; }

    /// <summary>The bytes one vertex takes.</summary>
    public int Stride => Influences * 3;

    public int VertexCount => Data.Length / Stride;

    /// <summary>
    /// Packs the vertices' joints and weights, <paramref name="influences"/> (4 or 8) a vertex: the weights of each vertex are
    /// sorted strongest first and rounded to 255ths that add up to 255, each within a 255th of its share. A vertex without
    /// weight follows its first joint.
    /// </summary>
    public static SkinData Pack(int influences, ReadOnlySpan<int> joints, ReadOnlySpan<float> weights)
    {
        if (influences is not (4 or 8))
        {
            throw new ArgumentOutOfRangeException(nameof(influences), influences, "A skin takes 4 or 8 joints a vertex.");
        }

        int vertexCount = joints.Length / influences;
        int stride = influences * 3;
        byte[] data = new byte[vertexCount * stride];
        Span<int> order = stackalloc int[influences];
        Span<byte> rounded = stackalloc byte[influences];
        for (int vertex = 0; vertex < vertexCount; vertex++)
        {
            ReadOnlySpan<int> vertexJoints = joints.Slice(vertex * influences, influences);
            ReadOnlySpan<float> vertexWeights = weights.Slice(vertex * influences, influences);
            SortStrongestFirst(vertexWeights, order);
            RoundWeights(vertexWeights, order, rounded);
            Span<byte> packed = data.AsSpan(vertex * stride, stride);
            for (int slot = 0; slot < influences; slot++)
            {
                int joint = vertexJoints[order[slot]];
                if (rounded[slot] == 0)
                {
                    joint = 0;
                }

                packed[slot * 2] = (byte)joint;
                packed[(slot * 2) + 1] = (byte)(joint >> 8);
                packed[(influences * 2) + slot] = rounded[slot];
            }
        }

        return new SkinData(influences, data);
    }

    /// <summary>How many of the rig's joints a pose needs for this skin: the highest joint a vertex names, plus one.</summary>
    public int CountJoints()
    {
        int count = 0;
        int vertexCount = VertexCount;
        for (int vertex = 0; vertex < vertexCount; vertex++)
        {
            for (int slot = 0; slot < Influences; slot++)
            {
                int joint = GetJoint(vertex, slot);
                count = Math.Max(count, joint + 1);
            }
        }

        return count;
    }

    /// <summary>The vertex's joint in the slot, strongest first.</summary>
    public int GetJoint(int vertex, int slot)
    {
        int offset = (vertex * Stride) + (slot * 2);
        return Data[offset] | (Data[offset + 1] << 8);
    }

    /// <summary>The vertex's weight in the slot, from 0 to 1.</summary>
    public float GetWeight(int vertex, int slot)
    {
        int offset = (vertex * Stride) + (Influences * 2) + slot;
        return Data[offset] / 255f;
    }

    private static void SortStrongestFirst(ReadOnlySpan<float> weights, Span<int> order)
    {
        for (int slot = 0; slot < order.Length; slot++)
        {
            order[slot] = slot;
        }

        for (int slot = 1; slot < order.Length; slot++)
        {
            int current = order[slot];
            int place = slot;
            while (place > 0 && weights[order[place - 1]] < weights[current])
            {
                order[place] = order[place - 1];
                place--;
            }

            order[place] = current;
        }
    }

    // Rounds each share down, then hands the 255ths left over to the shares rounded down the most, the stronger first among
    // equals, which keeps them strongest first.
    private static void RoundWeights(ReadOnlySpan<float> weights, ReadOnlySpan<int> order, Span<byte> rounded)
    {
        float total = 0;
        foreach (float weight in weights)
        {
            total += MathF.Max(weight, 0);
        }

        rounded.Clear();
        if (total <= 0)
        {
            rounded[0] = 255;
            return;
        }

        Span<float> remainders = stackalloc float[order.Length];
        int sum = 0;
        for (int slot = 0; slot < order.Length; slot++)
        {
            float share = MathF.Max(weights[order[slot]], 0) / total * 255;
            int value = Math.Min((int)share, 255);
            rounded[slot] = (byte)value;
            remainders[slot] = share - value;
            sum += value;
        }

        for (int left = 255 - sum; left > 0; left--)
        {
            int most = 0;
            for (int slot = 1; slot < remainders.Length; slot++)
            {
                if (remainders[slot] > remainders[most])
                {
                    most = slot;
                }
            }

            rounded[most]++;
            remainders[most] = float.MinValue;
        }
    }
}
