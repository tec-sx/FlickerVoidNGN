using System;
using System.Runtime.Intrinsics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Water.Looks;

namespace Straylight.Extensions.Water.Waves;

/// <summary>Chooses the waves of a body of water from its look: the same look gives the same waves, on every machine.</summary>
public static class WaveSet
{
    private const float Gravity = 9.81f;

    // Shorter waves than this many cells of the mesh are left to the surface's tilt.
    private const float CellsAWave = 4;

    // A river's ripples: their lengths in metres at a scale of 1, their shares of its height and where they stand at first; they run
    // down it at a share of the water's speed, as standing waves over a rough bed seem to.
    private const float RippleSpeed = 0.6f;

    /// <summary>
    /// The eight waves of a lake or the sea: one from each eighth of the lengths between double and half the look's, the longest along
    /// the heading (compass degrees; 0 runs toward -Z) and the others fanned round it, their heights a fixed share of their lengths,
    /// their speeds those of deep water (Finch, GPU Gems 1, chapter 1). A wave shorter than four of the mesh's cells is not geometric.
    /// </summary>
    public static WaterWaves Make(WaterLook look, float heading, float cell)
    {
        SeededRandom random = new SeededRandom((ulong)look.Seed);
        Span<float> lengths = stackalloc float[WaterWaves.Count];
        Span<float> turns = stackalloc float[WaterWaves.Count];
        Span<float> phases = stackalloc float[WaterWaves.Count];
        float squares = 0;
        for (int i = 0; i < WaterWaves.Count; i++)
        {
            float place = (i + random.NextSingle()) / WaterWaves.Count;
            lengths[i] = look.Wavelength * MathF.Pow(2, 1 - (2 * place));
            turns[i] = look.Spread * (random.NextSingle() - 0.5f);
            phases[i] = MathF.Tau * random.NextSingle();
            squares += lengths[i] * lengths[i];
        }

        turns[0] = 0;
        float share = look.Height / (2 * MathF.Sqrt(squares));
        WaterWaves waves = new WaterWaves();
        for (int i = 0; i < WaterWaves.Count; i++)
        {
            float length = lengths[i];
            float number = MathF.Tau / length;
            float amplitude = share * length;
            float frequency = MathF.Sqrt(Gravity * number) * look.Speed;
            float radians = float.DegreesToRadians(heading + turns[i]);
            float steepness = 0;
            if (amplitude > 0)
            {
                // So that the eight together never fold the surface into loops.
                steepness = look.Steepness / (number * amplitude * WaterWaves.Count);
            }

            float geometric = 0;
            if (length >= CellsAWave * cell)
            {
                geometric = 1;
            }

            waves.DirectionX = waves.DirectionX.WithElement(i, MathF.Sin(radians));
            waves.DirectionZ = waves.DirectionZ.WithElement(i, -MathF.Cos(radians));
            waves.Number = waves.Number.WithElement(i, number);
            waves.Frequency = waves.Frequency.WithElement(i, Whole(frequency));
            waves.Amplitude = waves.Amplitude.WithElement(i, amplitude);
            waves.Steepness = waves.Steepness.WithElement(i, steepness);
            waves.Phase = waves.Phase.WithElement(i, phases[i]);
            waves.Geometric = waves.Geometric.WithElement(i, geometric);
        }

        return waves;
    }

    /// <summary>
    /// The three ripples of a river whose water runs at this speed on the whole, in metres a second. One speed for all of it, as ripples
    /// that ran by the water's speed at each place would be drawn out and pressed together the longer the game runs.
    /// </summary>
    public static WaterWaves MakeRipples(WaterLook look, float speed)
    {
        Vector256<float> lengths = Vector256.Create(2.4f, 1.3f, 0.7f, 1, 1, 1, 1, 1) * look.RippleLength;
        WaterWaves waves = new WaterWaves();
        waves.Number = Vector256.Create(MathF.Tau) / lengths;
        waves.Amplitude = Vector256.Create(0.5f, 0.3f, 0.2f, 0, 0, 0, 0, 0);
        waves.Phase = Vector256.Create(0, 1.7f, 4.1f, 0, 0, 0, 0, 0);
        waves.Geometric = Vector256<float>.One;
        for (int i = 0; i < 3; i++)
        {
            float frequency = RippleSpeed * speed * waves.Number.GetElement(i);
            waves.Frequency = waves.Frequency.WithElement(i, Whole(frequency));
        }

        return waves;
    }

    // The nearest frequency that turns round whole in the waves' period.
    private static float Whole(float frequency)
    {
        double turns = Math.Round(frequency * WaterWaves.Period / Math.Tau);
        return (float)(turns * Math.Tau / WaterWaves.Period);
    }
}
