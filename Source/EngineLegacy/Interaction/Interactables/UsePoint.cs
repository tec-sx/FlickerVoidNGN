using System.Numerics;

using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Interactables;

/// <summary>
/// Where an interactable is touched, in its entity's space, when that is not its origin, and how it is used: from the side its face
/// points to (or both), anywhere up a span, from an exact spot, or by standing on it, as an elevator's platform; a part without an
/// interactable definition names its kind here.
/// </summary>
public struct UsePoint
{
    public UsePoint()
    {
    }

    /// <summary>What is touched.</summary>
    public Vector3 Offset { get; set; }

    /// <summary>Whether the interactor stands on the point to use it, as on an elevator's platform, instead of within reach of it.</summary>
    public bool StandOn { get; set; }

    /// <summary>The way its face points, flat; zero for none, used from any side.</summary>
    public Vector3 Face { get; set; }

    /// <summary>Whether it is used from both sides of its face, as a door, or from the side its face points to only.</summary>
    public bool TwoSided { get; set; }

    /// <summary>Metres above and below <see cref="Offset"/> it may be touched as well, as up a door's leaf; zero is a point.</summary>
    public float Span { get; set; }

    /// <summary>An exact spot to stand on to use it, which wins over every spot worked out; none works one out.</summary>
    public Vector3? Stand { get; set; }

    /// <summary>What it is, as <see cref="InteractableKinds.Door"/>, for a part that has no interactable definition; none takes the definition's.</summary>
    public Tag Kind { get; set; }
}
