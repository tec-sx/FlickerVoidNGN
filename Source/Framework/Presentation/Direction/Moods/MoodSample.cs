using System;
using System.Numerics;
using System.Numerics.Tensors;
using Straylight.Engine.Managers.Graphics.Rendering.Lens;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Engine.Managers.Graphics.Rendering.Post;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Framework.Presentation.Direction.Moods;

/// <summary>
/// A whole mood as a row of numbers in <see cref="MoodValues"/>' layout, with its five choices beside: what the mood director blends
/// layers into before writing the Engine's mood. Pattern: Value Object (kept and filled in place).
/// </summary>
public sealed class MoodSample
{
    public readonly float[] Numbers = new float[MoodValues.FloatCount];

    public TextureHandle Reflection;
    public TextureHandle Dirt;
    public TextureHandle Canvas;
    public LensFlare? Flare;
    public Tonemapper Tonemapper;

    /// <summary>The Engine's own defaults.</summary>
    public static MoodSample CreateDefaults()
    {
        MoodSample sample = new MoodSample();
        LightingMood mood = new LightingMood();
        MoodValues.Read(mood, sample);
        return sample;
    }

    public float GetNumber(int value)
    {
        return Numbers[MoodValues.GetOffset(value)];
    }

    public void SetNumber(int value, float number)
    {
        Numbers[MoodValues.GetOffset(value)] = number;
    }

    public Vector3 GetVector(int value)
    {
        int at = MoodValues.GetOffset(value);
        return new Vector3(Numbers[at], Numbers[at + 1], Numbers[at + 2]);
    }

    public void SetVector(int value, Vector3 vector)
    {
        int at = MoodValues.GetOffset(value);
        Numbers[at] = vector.X;
        Numbers[at + 1] = vector.Y;
        Numbers[at + 2] = vector.Z;
    }

    public void CopyFrom(MoodSample other)
    {
        Array.Copy(other.Numbers, Numbers, MoodValues.FloatCount);
        Reflection = other.Reflection;
        Dirt = other.Dirt;
        Canvas = other.Canvas;
        Flare = other.Flare;
        Tonemapper = other.Tonemapper;
    }

    /// <summary>
    /// This sample, from <paramref name="from"/> toward <paramref name="to"/> by the share: numbers and colours straight, directions
    /// turned (kept a unit long, <paramref name="to"/>'s where they meet head on), choices taken from <paramref name="to"/> halfway.
    /// </summary>
    public void Blend(MoodSample from, MoodSample to, float share)
    {
        ReadOnlySpan<float> start = from.Numbers;
        ReadOnlySpan<float> end = to.Numbers;
        Span<float> into = Numbers;
        TensorPrimitives.Lerp(start, end, share, into);
        Turn(MoodValues.SunDirection, to);
        Turn(MoodValues.MoonDirection, to);
        Turn(MoodValues.StarPole, to);
        Turn(MoodValues.FogWind, to);
        MoodSample chosen = from;
        if (share >= 0.5f)
        {
            chosen = to;
        }

        Reflection = chosen.Reflection;
        Dirt = chosen.Dirt;
        Canvas = chosen.Canvas;
        Flare = chosen.Flare;
        Tonemapper = chosen.Tonemapper;
    }

    /// <summary>Makes a direction a unit long again after a straight blend; one that came to nothing takes the other's.</summary>
    internal void Turn(int value, MoodSample to)
    {
        int at = MoodValues.GetOffset(value);
        float x = Numbers[at];
        float y = Numbers[at + 1];
        float z = Numbers[at + 2];
        float lengthSquared = (x * x) + (y * y) + (z * z);
        if (lengthSquared < 1e-12f)
        {
            Numbers[at] = to.Numbers[at];
            Numbers[at + 1] = to.Numbers[at + 1];
            Numbers[at + 2] = to.Numbers[at + 2];
            return;
        }

        float scale = 1 / MathF.Sqrt(lengthSquared);
        Numbers[at] = x * scale;
        Numbers[at + 1] = y * scale;
        Numbers[at + 2] = z * scale;
    }
}
