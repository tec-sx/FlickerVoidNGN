using System;
using Straylight.Extensions.Foliage.Plants;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Batches;
using Straylight.Framework.Physics.Shapes;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>A square of the world with the plants that stand in it, the batches that draw them and the body their trunks are. There are few, and each owns its rows.</summary>
internal sealed class FoliageCell
{
    /// <summary>A cell's side in metres, and how many squares each way it is cut into for low plants.</summary>
    public const float Size = 64;
    public const int Quarters = 4;

    public readonly int Column;
    public readonly int Row;
    public StandingPlant[] Plants = new StandingPlant[64];
    public int Count;

    /// <summary>How many of the plants keep others away from them.</summary>
    public int ClearerCount;

    /// <summary>The batches in the order of their keys, which name the plant, its individual and the square; a batch of stumps has no plant.</summary>
    public ulong[] BatchKeys = Array.Empty<ulong>();
    public BatchHandle[] Batches = Array.Empty<BatchHandle>();
    public Plant?[] BatchPlants = Array.Empty<Plant?>();
    public int BatchCount;

    /// <summary>The trunks' body, none while no plant of the cell blocks.</summary>
    public Entity Body;
    public ShapeHandle Shape;
    public bool IsDirty;

    /// <summary>Its plants are placed again, not only written again.</summary>
    public bool IsPlaced;

    public FoliageCell(int column, int row)
    {
        Column = column;
        Row = row;
    }

    public static long KeyOf(int column, int row)
    {
        return (long)column << 32 | (uint)row;
    }

    public ref StandingPlant Add()
    {
        if (Count == Plants.Length)
        {
            Array.Resize(ref Plants, Count * 2);
        }

        Count++;
        return ref Plants[Count - 1];
    }
}
