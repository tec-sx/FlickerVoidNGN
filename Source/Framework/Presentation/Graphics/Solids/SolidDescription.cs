using System.Numerics;

namespace Straylight.Framework.Graphics.Solids;

/// <summary>
/// What a solid's row is made with: the shape, where it came from (a box's size while it is still one, the <c>.slsolid</c> file it was
/// read from, or neither for points and faces of its own), its material, and the body it is given.
/// </summary>
public struct SolidDescription
{
    public Solid Shape;

    /// <summary>The box's size while the shape is still that box, else zero.</summary>
    public Vector3 Box;

    /// <summary>The <c>.slsolid</c> the shape was read from, else empty.</summary>
    public string File;

    /// <summary>The <c>.slmat</c> it is drawn with; empty for the default.</summary>
    public string Material;

    public SolidBodyType Body;

    /// <summary>What its body is made of when that is not the shape seen, as a ramp under a stair's steps; null for the shape.</summary>
    public Solid? BodyShape;

    /// <summary>A dynamic body's mass in kilograms; 0 takes it from the hull at the density of water.</summary>
    public float Mass;

    /// <summary>Its texture is measured from its own origin and not from each face's top left, so it runs on over solids side by side that share a place, as a building's walls.</summary>
    public bool SharesTexture;

    /// <summary>The round walls a shared texture runs along, on this solid's faces that are theirs; null for none.</summary>
    public TextureBend[]? Bends;

    /// <summary>Paths go round it.</summary>
    public bool IsObstacle;

    /// <summary>A solid of its own points and faces with a static body that paths go round, drawn with the default material.</summary>
    public static SolidDescription Of(Solid shape)
    {
        SolidDescription description = new SolidDescription();
        description.Shape = shape;
        description.File = string.Empty;
        description.Material = string.Empty;
        description.Body = SolidBodyType.Static;
        description.IsObstacle = true;
        return description;
    }

    /// <summary>A box of the size standing on its origin, written as a box until its shape changes.</summary>
    public static SolidDescription OfBox(Vector3 size)
    {
        Solid box = Solid.Box(size);
        SolidDescription description = Of(box);
        description.Box = size;
        return description;
    }
}
