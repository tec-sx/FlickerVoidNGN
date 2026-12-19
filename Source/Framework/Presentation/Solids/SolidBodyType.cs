namespace Straylight.Framework.Presentation.Solids;

/// <summary>
/// The body a solid is given: none, a static or kinematic one of its own triangles (walls, floors, a couch; a lift), or a dynamic one
/// of the convex hull of its points (a crate that falls, a door's leaf on a joint).
/// </summary>
public enum SolidBodyType
{
    Static,
    Kinematic,
    Dynamic,
    None,
}
