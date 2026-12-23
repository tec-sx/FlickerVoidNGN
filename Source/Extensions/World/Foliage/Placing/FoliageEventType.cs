namespace Straylight.Extensions.Foliage.Placing;

public enum FoliageEventType : byte
{
    Felled,
    Cleared,
    Regrown,

    /// <summary>Something that touches came into a plant high enough to rustle.</summary>
    Entered,
}
