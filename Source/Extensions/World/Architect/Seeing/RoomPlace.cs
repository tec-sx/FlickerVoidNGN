using System.Numerics;

namespace Straylight.Extensions.Architect.Seeing;

/// <summary>A room's box in its building's space, and how much of the outside is muted for who stands in it.</summary>
internal struct RoomPlace
{
    public int Storey;
    public Vector3 Min;
    public Vector3 Max;
    public float OutsideMuted;
}
