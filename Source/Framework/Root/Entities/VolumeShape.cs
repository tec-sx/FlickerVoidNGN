using System.Numerics;

namespace Straylight.Framework.Entities;

/// <summary>A volume's shape and its whole size along its entity's own axes, centred on the entity.</summary>
public struct VolumeShape
{
    public VolumeShapeType Type;
    public Vector3 Size;

    public VolumeShape(VolumeShapeType type, Vector3 size)
    {
        Type = type;
        Size = size;
    }
}
