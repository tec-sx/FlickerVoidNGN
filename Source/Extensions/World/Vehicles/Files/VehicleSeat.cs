using System.Numerics;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>A place for one person: where they sit, which way they face, the door they use and where they stand to get in.</summary>
public struct VehicleSeat
{
    public string Id;

    /// <summary>Whoever sits here drives; one seat at most.</summary>
    public bool Drives;

    /// <summary>Where the small of their back meets what they sit on.</summary>
    public Vector3 Sit;

    /// <summary>Degrees to the left of the nose.</summary>
    public float Facing;

    /// <summary>Degrees their back leans back from upright; less than 0 over handlebars.</summary>
    public float Lean;

    /// <summary>How high their head may come: who is taller leans back further. 0 for no roof over them.</summary>
    public float Roof;

    /// <summary>The part that is its door; empty for none.</summary>
    public string Door;

    public Vector3 Stand;

    /// <summary>Whether <see cref="LeftFoot"/> and <see cref="RightFoot"/> say where the soles rest; else they hang as from a chair.</summary>
    public bool HasFeet;

    public Vector3 LeftFoot;
    public Vector3 RightFoot;

    /// <summary>Whether <see cref="LeftHand"/> and <see cref="RightHand"/> say what the person holds; else the hands lie on the knees.</summary>
    public bool HasHands;

    public Vector3 LeftHand;
    public Vector3 RightHand;

    /// <summary>The animator's parameter that is 1 while someone sits here.</summary>
    public string Parameter;

    /// <summary>Whether the person is not drawn while they sit here.</summary>
    public bool Hidden;

    /// <summary>Moves it with where its feet rest and where one stands beside it; what its hands hold stays.</summary>
    public void Move(Vector3 way)
    {
        Sit += way;
        LeftFoot += way;
        RightFoot += way;
        Stand.Z += way.Z;
    }
}
