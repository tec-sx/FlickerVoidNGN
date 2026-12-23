namespace Straylight.Extensions.Terrain.Ground;

/// <summary>The data of a ground that brushes write: heights, control and tone a sample, holes a cell.</summary>
public enum TerrainDataType : byte
{
    /// <summary>Metres above the ground's entity, a float a sample.</summary>
    Heights,

    /// <summary>A sample's layers: the base's number in the lowest byte, the overlay's in the next, and how much the overlay covers (0 to 255) in the third.</summary>
    Control,

    /// <summary>A sample's painted tone: red, green and blue as a multiplier (128 changes nothing) and, in the highest byte, how damp it is.</summary>
    Tone,

    /// <summary>A byte a cell, the square between four samples: its lowest bit cuts a hole.</summary>
    Cells,
}
