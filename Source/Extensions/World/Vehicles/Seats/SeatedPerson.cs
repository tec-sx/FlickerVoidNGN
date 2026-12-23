using System.Numerics;
using Straylight.Framework.Animation.Procedural;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;

namespace Straylight.Extensions.Vehicles.Seats;

/// <summary>Someone in a seat, how they sit there, and what they get back as they leave it.</summary>
internal sealed class SeatedPerson
{
    public Vehicle Vehicle = null!;
    public int Seat;

    /// <summary>How far they are down in the seat, from 0 at <see cref="Beside"/>, in the vehicle's space, to 1.</summary>
    public float Share = 1;
    public Transform Beside;
    public SeatedBody Body;

    /// <summary>Where the vehicle, the hips and the left hand were as they were placed last.</summary>
    public Matrix4x4 World;
    public Vector3 Hips;
    public Vector3 Hand;

    /// <summary>What they stood under before, and their body in the world.</summary>
    public Entity Parent;
    public bool HadCollider;
    public BodyDescription Collider;
}
