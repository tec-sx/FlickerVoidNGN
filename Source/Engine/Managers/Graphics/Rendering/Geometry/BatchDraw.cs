using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>
/// What an instance batch draws with this frame: its row, the mesh it draws (its own or its stand-in), its copies on the GPU, the
/// list of those the view's cull kept, the indirect arguments the cull writes for each part, the box round every copy, and whether
/// the camera sees that box.
/// </summary>
internal struct BatchDraw
{
    public int Row;
    public MeshHandle Mesh;
    public GpuBuffer Copies;
    public GpuBuffer Visible;
    public GpuBuffer Arguments;
    public int CopyCount;
    public uint Scales;
    public float MiddleScale;
    public BoundingSphere Sphere;
    public Bounds Box;
    public bool InView;
}
