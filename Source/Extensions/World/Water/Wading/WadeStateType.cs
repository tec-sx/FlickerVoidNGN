namespace Straylight.Extensions.Water.Wading;

/// <summary>How deep in the water a mover is.</summary>
public enum WadeStateType : byte
{
    Dry,
    Wading,

    /// <summary>Off the bed, at the surface.</summary>
    Swimming,

    /// <summary>On the bed with its head under: one that does not swim.</summary>
    Under,
}
