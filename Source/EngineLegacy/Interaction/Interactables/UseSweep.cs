using System.Numerics;

namespace FlickerVoid.EngineLegacy.Interaction.Interactables;

/// <summary>The ground a thing sweeps as it opens, as a door's leaf turning about its hinge, in its entity's space.</summary>
public struct UseSweep
{
    /// <summary>The foot of the hinge.</summary>
    public Vector3 Pivot { get; set; }

    /// <summary>Metres from the pivot to the free edge.</summary>
    public float Radius { get; set; }

    /// <summary>Whether it sweeps the side its use point's face points to, or the side behind.</summary>
    public bool Front { get; set; }
}
