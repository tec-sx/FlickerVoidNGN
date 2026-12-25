using System.Numerics;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>
/// What is cut away from the view, never from shadows and traced light, so that one sees into a building: whatever stands between the
/// camera and a room's box, and whatever of a house stands higher than a height inside the house's box. Meshes marked
/// <see cref="MeshFlags.Uncut"/> stay. Both boxes are turned about the world's up axis by <see cref="Turn"/>.
/// </summary>
public struct Cutaway
{
    /// <summary>Whether what stands before the room is cut, and the world outside it muted by <see cref="OutsideMuted"/>.</summary>
    public bool OpensRoom;
    public Vector3 RoomMin;
    public Vector3 RoomMax;

    /// <summary>How far the world outside the room is greyed and darkened, from 0 to 1.</summary>
    public float OutsideMuted;

    /// <summary>Whether what is higher than <see cref="Top"/> in the house's box is cut.</summary>
    public bool OpensHouse;
    public Vector3 HouseMin;
    public Vector3 HouseMax;
    public float Top;

    /// <summary>The metres over <see cref="Top"/> in which the house thins out grain by grain, for while the height moves; 0 cuts it clean.</summary>
    public float Soft;

    /// <summary>The sine of the boxes' turn, at most an eighth of a turn either way: a box further round is the same one with its sides exchanged.</summary>
    public float Turn;
}
