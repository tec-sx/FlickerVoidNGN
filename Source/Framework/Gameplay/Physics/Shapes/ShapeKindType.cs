namespace Straylight.Framework.Physics.Shapes;

/// <summary>What a shape of the <see cref="ShapeTable"/> was made as.</summary>
public enum ShapeKindType : byte
{
    Box,
    Sphere,
    Capsule,
    Hull,
    Triangles,
    Compound,
    HeightField,
}
