using System;
using System.Numerics;

namespace Straylight.Engine.Graphics.Rendering.Lights;

/// <summary>
/// The one wind of a scene, as a mood sets it: its way and speed, and gusts that travel along with it, fronts 32 metres apart with
/// ripples of 8 metres over them. The same sums as Sway.hlsl's, for what the processor moves.
/// </summary>
public struct Wind
{
    /// <summary>How far the air goes before its gusts repeat, in metres.</summary>
    public const float TravelTurn = 64;

    /// <summary>How long the swinging goes before it starts over, in seconds.</summary>
    public const float TimeTurn = 4096;

    /// <summary>The way it blows, level, of length 1.</summary>
    public Vector2 Along;

    /// <summary>Its mean speed in metres a second.</summary>
    public float Speed;

    /// <summary>How far the gusts take the speed from its mean, from 0 to 1.</summary>
    public float Gusts;

    /// <summary>How far the air has gone, in metres, within <see cref="TravelTurn"/>.</summary>
    public float Travel;

    /// <summary>The seconds of weather seen, within <see cref="TimeTurn"/>.</summary>
    public float Time;

    /// <summary>The wind's speed at a place, in metres a second.</summary>
    public readonly float SpeedAt(float x, float z)
    {
        Vector2 place = new Vector2(x, z);
        float along = Vector2.Dot(place, Along) - Travel;
        float across = (z * Along.X) - (x * Along.Y);
        float front = MathF.Sin((along * MathF.Tau / 32) + (1.3f * MathF.Sin(across * MathF.Tau / 64)));
        float ripple = MathF.Sin((along * MathF.Tau / 8) + 2.1f + (0.9f * MathF.Sin(across * MathF.Tau / 16)));
        float gust = Math.Clamp(0.5f + (0.35f * front) + (0.15f * ripple), 0, 1);
        return Speed * (1 - Gusts + (2 * Gusts * gust));
    }

    /// <summary>Moves on to a time of the weather with the mood's wind; a time before the last moves nothing but the clock.</summary>
    public void Follow(LightingMood mood, double time, double last)
    {
        Vector2 way = new Vector2(mood.FogWind.X, mood.FogWind.Z);
        Along = Vector2.UnitX;
        if (way.LengthSquared() > 1e-8f)
        {
            Along = Vector2.Normalize(way);
        }

        Speed = Math.Max(mood.Wind, 0);
        Gusts = Math.Clamp(mood.WindGust, 0, 1);
        Time = (float)(time - (Math.Floor(time / TimeTurn) * TimeTurn));
        double step = Math.Max(time - last, 0) * Speed;
        double travel = Travel + step;
        Travel = (float)(travel - (Math.Floor(travel / TravelTurn) * TravelTurn));
    }
}
