using System;
using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Terrain.Modifiers;

/// <summary>
/// One path, area or hole an owner laid over the ground. They sort by what is laid over what: rivers' beds, then dykes and roads, then
/// areas that lower, that raise and that do both, then holes; of one sort by their owners' ids, so a scene gives the same ground
/// however it was loaded.
/// </summary>
internal sealed class Modifier : IComparable<Modifier>
{
    public readonly Entity Owner;
    public readonly ModifierType Type;

    /// <summary>The layer it paints where it is flat; empty for none.</summary>
    public string Layer;

    public TerrainModifierModeType Mode;

    /// <summary>The metres over which it eases back to the ground beside it.</summary>
    public float Bank;

    /// <summary>A path's points in the world with their half widths; an outline's (x, height, z, 0).</summary>
    public Vector4[] Points = Array.Empty<Vector4>();

    /// <summary>What it reaches, seen from above.</summary>
    public Vector2 Min;
    public Vector2 Max;

    private readonly ulong _id;

    public Modifier(Entity owner, ulong id, ModifierType type, string layer)
    {
        Owner = owner;
        Type = type;
        Layer = layer;
        _id = id;
    }

    public int CompareTo(Modifier? other)
    {
        if (other is null)
        {
            return 1;
        }

        int order = GetSort().CompareTo(other.GetSort());
        if (order == 0)
        {
            order = _id.CompareTo(other._id);
        }

        return order;
    }

    /// <summary>Finds what it reaches, once its points and its bank are set.</summary>
    public void Measure()
    {
        Min = new Vector2(float.MaxValue);
        Max = new Vector2(float.MinValue);
        for (int i = 0; i < Points.Length; i++)
        {
            Vector2 place = new Vector2(Points[i].X, Points[i].Z);
            Vector2 reach = new Vector2(Points[i].W + Bank);
            Min = Vector2.Min(Min, place - reach);
            Max = Vector2.Max(Max, place + reach);
        }
    }

    private int GetSort()
    {
        if (Type == ModifierType.Path)
        {
            return Math.Min((int)Mode, 1);
        }

        if (Type == ModifierType.Area)
        {
            return 2 + (int)Mode;
        }

        return 5;
    }
}
