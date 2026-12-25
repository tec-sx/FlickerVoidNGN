using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Architect.Elevators;

/// <summary>A storey a lift stops at: its floor's height in the building, where one waits before its door, and the door's two leaves.</summary>
public struct ElevatorStop
{
    /// <summary>The storey's id in the plan.</summary>
    public int Storey;
    public float Level;

    /// <summary>In the world, on the floor before the door.</summary>
    public Vector3 Landing;
    public Entity LeafA;
    public Entity LeafB;

    /// <summary>The scene's call button beside the door, or none.</summary>
    public Entity Button;

    /// <summary>Whether the story shut it: the lift passes it and nobody can call from it.</summary>
    public bool IsShut;
}
