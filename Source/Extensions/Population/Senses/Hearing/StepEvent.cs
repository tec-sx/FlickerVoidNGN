using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Hearing;

/// <summary>A walker's step, for the game to sound: what the player hears of it is what others hear.</summary>
public struct StepEvent
{
    public Entity Walker;
    public Vector3 Point;

    /// <summary>The ground's tag under <c>Surface</c>; none when it carries none.</summary>
    public Tag Ground;
    public float Loudness;
}
