using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Awareness;

/// <summary>A perceiver saw a mark on one it is sure of, in the last pass of the senses: a drawn weapon, a theft. What it thinks of it is the game's.</summary>
public struct WitnessEvent
{
    public Entity Perceiver;
    public Entity Subject;

    /// <summary>What the act was done to, such as the till or the victim; none for a lasting mark.</summary>
    public Entity About;
    public Tag Mark;
    public Vector3 Point;

    /// <summary>By the world's clock, in hours since its first midnight.</summary>
    public double Hours;
}
