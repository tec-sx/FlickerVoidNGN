using System.Numerics;

using Straylight.Extensions.Foliage.Placing;

namespace Straylight.Editor.Core.Landscape;

/// <summary>One painted plant picked in the view, and where it stands.</summary>
public struct PickedPlant
{
    public Vector3 Place;
    public FieldCopy Copy;
}
