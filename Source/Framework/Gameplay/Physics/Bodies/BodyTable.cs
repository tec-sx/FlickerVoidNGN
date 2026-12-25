using System;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Shapes;
using Jolt = JoltPhysicsSharp;

namespace Straylight.Framework.Physics.Bodies;

/// <summary>
/// The bodies, one array per field by row: Jolt's id, kind, layer, shape, the place before and after the last step that moved
/// them (so drawing can sit between the two), and the kinematic target asked for. Rows stay packed: removing moves the last into
/// the gap.
/// </summary>
internal sealed class BodyTable
{
    public readonly EntityMap Map;
    public uint[] Ids;

    /// <summary>The binding's object of each body, held here as the binding only remembers it weakly and would make it again after every collection.</summary>
    public Jolt.Body?[] Bodies;
    public BodyKindType[] Kinds;
    public PhysicsLayerType[] Layers;
    public ShapeHandle[] Shapes;
    public bool[] Obstacles;
    public bool[] Owned;
    public float[] Masses;
    public float[] Frictions;
    public float[] Restitutions;
    public Vector3[] CentersOfMass;
    public float[] LinearDampings;
    public float[] AngularDampings;
    public Vector3[] PreviousPositions;
    public Quaternion[] PreviousRotations;
    public Vector3[] Positions;
    public Quaternion[] Rotations;
    public int[] ReadSteps;
    public int[] MovedFrames;
    public int[] DrivenSteps;
    public bool[] HasTarget;
    public Vector3[] TargetPositions;
    public Quaternion[] TargetRotations;

    public BodyTable(int capacity)
    {
        Map = new EntityMap(capacity);
        int size = Map.Capacity;
        Ids = new uint[size];
        Bodies = new Jolt.Body?[size];
        Kinds = new BodyKindType[size];
        Layers = new PhysicsLayerType[size];
        Shapes = new ShapeHandle[size];
        Obstacles = new bool[size];
        Owned = new bool[size];
        Masses = new float[size];
        Frictions = new float[size];
        Restitutions = new float[size];
        CentersOfMass = new Vector3[size];
        LinearDampings = new float[size];
        AngularDampings = new float[size];
        PreviousPositions = new Vector3[size];
        PreviousRotations = new Quaternion[size];
        Positions = new Vector3[size];
        Rotations = new Quaternion[size];
        ReadSteps = new int[size];
        MovedFrames = new int[size];
        DrivenSteps = new int[size];
        HasTarget = new bool[size];
        TargetPositions = new Vector3[size];
        TargetRotations = new Quaternion[size];
    }

    public int Count
    {
        get
        {
            return Map.Count;
        }
    }

    public int Add(Entity entity)
    {
        int row = Map.Add(entity);
        if (Ids.Length < Map.Capacity)
        {
            Grow(Map.Capacity);
        }

        return row;
    }

    /// <summary>Removes the entity's row; false when it had none. The row that moved into the gap keeps its fields.</summary>
    public bool Remove(Entity entity, out int row, out int movedRow)
    {
        if (!Map.Remove(entity, out row, out movedRow))
        {
            return false;
        }

        if (row != movedRow)
        {
            Ids[row] = Ids[movedRow];
            Bodies[row] = Bodies[movedRow];
            Kinds[row] = Kinds[movedRow];
            Layers[row] = Layers[movedRow];
            Shapes[row] = Shapes[movedRow];
            Obstacles[row] = Obstacles[movedRow];
            Owned[row] = Owned[movedRow];
            Masses[row] = Masses[movedRow];
            Frictions[row] = Frictions[movedRow];
            Restitutions[row] = Restitutions[movedRow];
            CentersOfMass[row] = CentersOfMass[movedRow];
            LinearDampings[row] = LinearDampings[movedRow];
            AngularDampings[row] = AngularDampings[movedRow];
            PreviousPositions[row] = PreviousPositions[movedRow];
            PreviousRotations[row] = PreviousRotations[movedRow];
            Positions[row] = Positions[movedRow];
            Rotations[row] = Rotations[movedRow];
            ReadSteps[row] = ReadSteps[movedRow];
            MovedFrames[row] = MovedFrames[movedRow];
            DrivenSteps[row] = DrivenSteps[movedRow];
            HasTarget[row] = HasTarget[movedRow];
            TargetPositions[row] = TargetPositions[movedRow];
            TargetRotations[row] = TargetRotations[movedRow];
        }

        Bodies[movedRow] = null;
        return true;
    }

    private void Grow(int size)
    {
        Array.Resize(ref Ids, size);
        Array.Resize(ref Bodies, size);
        Array.Resize(ref Kinds, size);
        Array.Resize(ref Layers, size);
        Array.Resize(ref Shapes, size);
        Array.Resize(ref Obstacles, size);
        Array.Resize(ref Owned, size);
        Array.Resize(ref Masses, size);
        Array.Resize(ref Frictions, size);
        Array.Resize(ref Restitutions, size);
        Array.Resize(ref CentersOfMass, size);
        Array.Resize(ref LinearDampings, size);
        Array.Resize(ref AngularDampings, size);
        Array.Resize(ref PreviousPositions, size);
        Array.Resize(ref PreviousRotations, size);
        Array.Resize(ref Positions, size);
        Array.Resize(ref Rotations, size);
        Array.Resize(ref ReadSteps, size);
        Array.Resize(ref MovedFrames, size);
        Array.Resize(ref DrivenSteps, size);
        Array.Resize(ref HasTarget, size);
        Array.Resize(ref TargetPositions, size);
        Array.Resize(ref TargetRotations, size);
    }
}
