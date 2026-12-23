using System;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Extensions.Water;

/// <summary>Touches of the water anybody asks for in a frame: a thrown stone, a drop, a pole; nothing without a picture.</summary>
public sealed class RippleList
{
    public const float LeastRadius = 0.05f;
    public const float MostRadius = 4;
    public const float MostStrength = 0.15f;

    // What the renderer makes of a touch's fall in a step of the ripples: WaterSimulation.hlsl's Splash at 60 steps a second.
    private const float SpeedOfStrength = 60 / 0.2f;

    private readonly TouchPoints? _touches;

    internal RippleList(Game game)
    {
        if (game.Graphics is not null)
        {
            _touches = game.Graphics.GetScene(RenderLayers.World).Touches;
        }
    }

    /// <summary>Lifts the surface at the point by so many metres over the radius, or presses it down below 0; rings run out from it.</summary>
    public void Add(Vector3 point, float radius, float strength)
    {
        float held = Math.Clamp(strength, -MostStrength, MostStrength);
        Vector3 velocity = new Vector3(0, held * SpeedOfStrength, 0);
        Touch(point, radius, velocity);
    }

    /// <summary>Something that moves in the surface: a bow wave before it, a wake behind it.</summary>
    internal void Touch(Vector3 point, float radius, Vector3 velocity)
    {
        if (_touches is null || !Finite.Is(point) || !Finite.Is(velocity) || !float.IsFinite(radius))
        {
            return;
        }

        float held = Math.Clamp(radius, LeastRadius, MostRadius);
        _touches.Add(point, held, velocity);
    }
}
