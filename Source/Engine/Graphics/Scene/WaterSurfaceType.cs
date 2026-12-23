namespace Straylight.Engine.Graphics.Scene;

/// <summary>How a water surface's mesh lies.</summary>
public enum WaterSurfaceType : byte
{
    /// <summary>In the world, its heights over the surface's level: a lake.</summary>
    Sheet,

    /// <summary>
    /// Along a course, its heights over the surface's level; each vertex's normal holds in place of a normal the distance along the
    /// course, the share across it (-1 the left bank, 1 the right) and the speed of the water: a river.
    /// </summary>
    Ribbon,

    /// <summary>
    /// Round the view's focus and moved with it by whole steps of its coarsest cell; each vertex's normal holds in place of a normal
    /// the size of the cells round it, whose waves it can carry: the sea.
    /// </summary>
    Following,
}
