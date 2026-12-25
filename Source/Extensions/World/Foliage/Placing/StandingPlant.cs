using System.Numerics;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>One plant of a cell: a row of its cell's table, read whole whenever the cell is written.</summary>
internal struct StandingPlant
{
    public PlantId Id;
    public Vector3 Position;
    public float Turn;
    public float Scale;

    /// <summary>The library's plant, and which of its individuals.</summary>
    public Plant Plant;
    public byte Variant;
    public PlantStateType State;

    /// <summary>Its place in the thinning: a batch draws those of the least first.</summary>
    public float Rank;

    /// <summary>Metres round it in which what is placed after it does not stand.</summary>
    public float KeepsClear;
}
