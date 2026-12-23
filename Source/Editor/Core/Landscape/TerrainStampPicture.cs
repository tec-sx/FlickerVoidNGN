using System;
using System.Collections.Generic;

namespace Straylight.Editor.Core.Landscape;

/// <summary>A square picture of heights, 0 to 1, that the Stamp tool lays on the ground.</summary>
public sealed class TerrainStampPicture
{
    public const int Side = 128;

    /// <summary>The pictures the editor makes itself.</summary>
    public static readonly IReadOnlyList<TerrainStampPicture> All = new TerrainStampPicture[]
    {
        new TerrainStampPicture("Hill"),
        new TerrainStampPicture("Mesa"),
        new TerrainStampPicture("Crater"),
        new TerrainStampPicture("Ridge"),
        new TerrainStampPicture("Dune"),
    };

    private readonly float[] _heights = new float[Side * Side];

    private TerrainStampPicture(string name)
    {
        Name = name;
        for (int row = 0; row < Side; row++)
        {
            for (int column = 0; column < Side; column++)
            {
                float x = ((column + 0.5f) / Side * 2) - 1;
                float z = ((row + 0.5f) / Side * 2) - 1;
                _heights[(row * Side) + column] = GetHeight(name, x, z);
            }
        }
    }

    public string Name { get; }

    /// <summary>Row by row from its north-west corner.</summary>
    public ReadOnlySpan<float> Heights
    {
        get { return _heights; }
    }

    public override string ToString()
    {
        return Name;
    }

    // Each is 0 at the picture's rim, so a stamp leaves no square on the ground.
    private static float GetHeight(string name, float x, float z)
    {
        float away = MathF.Sqrt((x * x) + (z * z));
        float hill = Ease(1 - away);
        switch (name)
        {
            case "Mesa":
                return Ease((1 - away) * 2.5f);
            case "Crater":
                float rim = (away - 0.6f) / 0.22f;
                return MathF.Exp(-rim * rim) * Ease((1 - away) * 5);
            case "Ridge":
                float bend = 0.22f * MathF.Sin(x * 4);
                float crest = 1 - (MathF.Abs(z - bend) / 0.55f);
                return Ease(crest) * Ease((1 - MathF.Abs(x)) * 2) * (0.8f + (0.2f * MathF.Cos(x * 9)));
            case "Dune":
                float side = x + (0.35f * z * z);
                float slope = (side + 1) / 1.35f;
                if (side > 0.35f)
                {
                    slope = (0.7f - side) / 0.35f;
                }

                return Ease(slope) * Ease((1 - away) * 2);
            default:
                return hill;
        }
    }

    private static float Ease(float value)
    {
        float held = Math.Clamp(value, 0, 1);
        return held * held * (3 - (2 * held));
    }
}
