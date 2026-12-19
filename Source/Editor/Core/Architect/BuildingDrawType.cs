namespace Straylight.Editor.Core.Architect;

/// <summary>How Greybox's Building tool draws the shape.</summary>
public enum BuildingDrawType
{
    /// <summary>Corner by corner, the first clicked again to close.</summary>
    Corners,

    /// <summary>Four corners in one drag.</summary>
    Rectangle,
}
