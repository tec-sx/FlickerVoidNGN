using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Geometry;

/// <summary>
/// What an instance batch draws with this frame: its row, the mesh it draws (its own or its stand-in), its copies on the GPU, the
/// list of those the view's cull kept, the indirect arguments the cull writes for each part, the box round every copy, whether the
/// camera sees that box, and the level of detail, copies and scales the view draws it with.
/// </summary>
internal struct BatchDraw
{
    public int Row;
    public MeshHandle Mesh;
    public GpuBuffer Copies;
    public GpuBuffer Visible;
    public GpuBuffer Arguments;
    public int CopyCount;

    /// <summary>The first copies the view draws, all of them but for a batch that thins far away.</summary>
    public int ViewCount;
    public int Level;
    public uint Scales;
    public float MiddleScale;
    public BoundingSphere Sphere;
    public Bounds Box;
    public bool InView;
}
