using System;

namespace Straylight.Framework.Navigation.Movers;

/// <summary>What a mover is made with: how fast it walks, runs and turns, how high its place stands over the ground, and whether its clips move it.</summary>
public struct MoverDescription
{
    /// <summary>Metres a second, walking.</summary>
    public float Speed;

    /// <summary>Metres a second, running.</summary>
    public float RunSpeed;

    /// <summary>Radians a second; 0 turns at once.</summary>
    public float TurnSpeed;

    /// <summary>How far above the ground the mover's place is: half its height for a body round its middle, 0 for a place at its feet.</summary>
    public float GroundOffset;

    /// <summary>The kinds of ground it never enters, bit k for kind k of <see cref="Ground.NavigationAreas"/>; 0 refuses none.</summary>
    public uint RefusedKinds;

    /// <summary>True when Animation tells how far it moved, through <see cref="MoverTable.ApplyRootMotion"/>, in place of its speeds.</summary>
    public bool UsesRootMotion;

    /// <summary>Walking at the speed given, running at twice it, turning a full circle a second.</summary>
    public static MoverDescription Of(float speed)
    {
        MoverDescription description = new MoverDescription();
        description.Speed = speed;
        description.RunSpeed = speed * 2;
        description.TurnSpeed = MathF.Tau;
        return description;
    }
}
