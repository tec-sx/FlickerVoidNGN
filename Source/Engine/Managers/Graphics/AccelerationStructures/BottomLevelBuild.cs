namespace Straylight.Engine.Managers.Graphics.AccelerationStructures;

/// <summary>A bottom-level acceleration structure to build from its geometry, or to refit to the geometry's new vertex positions.</summary>
public struct BottomLevelBuild
{
    public GpuAccelerationStructure Structure;
    public BottomLevelGeometry Geometry;
    public bool Refit;

    public BottomLevelBuild(GpuAccelerationStructure structure, BottomLevelGeometry geometry, bool refit = false)
    {
        Structure = structure;
        Geometry = geometry;
        Refit = refit;
    }
}
