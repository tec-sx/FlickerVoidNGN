namespace Straylight.Extensions.Foliage.Placing;

/// <summary>What became of a plant while playing.</summary>
internal enum PlantStateType : byte
{
    Stands,

    /// <summary>Cut down, its stump left.</summary>
    Felled,

    /// <summary>Mown or burnt away: nothing left.</summary>
    Cleared,
}
