namespace Straylight.Extensions.Props.Files;

/// <summary>How a part's solid is written in its file: by its points and faces, or by the few numbers it is made from.</summary>
public enum PropShapeType : byte
{
    Free,
    Box,
    Wedge,
    Cylinder,
    Lathe,
}
