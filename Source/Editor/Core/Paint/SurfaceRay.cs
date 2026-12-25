using Straylight.Engine.Services.Mathematics;

namespace Straylight.Editor.Core.Paint;

/// <summary>A ray that asks a mesh's shape what it meets, told in the mesh's own space, where its distances are still metres of the world.</summary>
public struct SurfaceRay
{
    public Ray Ray;

    /// <summary>The mesh is drawn as in a mirror, so its fronts are wound the other way.</summary>
    public bool IsMirrored;

    /// <summary>The cutaway hides all that is met before this distance, as it stands before the room one looks into.</summary>
    public float RoomFrom;

    /// <summary>The cutaway hides what is met between these distances, the storeys over the one one looks into; none while the first is past the second.</summary>
    public float HouseFrom;
    public float HouseTo;

    public void HideNothing()
    {
        RoomFrom = 0;
        HouseFrom = 1;
        HouseTo = 0;
    }

    /// <summary>Whether what is met at a distance is hidden.</summary>
    public readonly bool Hides(float distance)
    {
        return distance < RoomFrom || (distance >= HouseFrom && distance <= HouseTo);
    }
}
