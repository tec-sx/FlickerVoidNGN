using System;
using Straylight.Engine.Managers.Graphics.Rendering.Geometry;

using Straylight.Engine.Managers.Graphics.AccelerationStructures;
using Straylight.Engine.Managers.Graphics.Meshes;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Geometry;

/// <summary>Builds the ray structures of mesh parts on a device with ray queries, with floor meshes to trace.</summary>
internal sealed class MeshStructuresTestsBuilder : IDisposable
{
    private readonly RendererTestsBuilder _renderer = new RendererTestsBuilder();
    private MeshStructures? _structures;
    private int _meshes;

    /// <summary>Skips the test where the device has no ray queries.</summary>
    public MeshStructures Build()
    {
        _renderer.Build();
        _renderer.TraceRays();
        _structures = new MeshStructures(_renderer.Graphics.Device);
        return _structures;
    }

    public MeshHandle AddMesh()
    {
        _meshes++;
        return _renderer.AddFloorMesh("Floor" + _meshes, false);
    }

    /// <summary>Uses the mesh's first part this frame, as a draw of it does.</summary>
    public GpuAccelerationStructure Use(MeshHandle mesh)
    {
        MeshTable meshes = _renderer.Graphics.Meshes;
        ReadOnlySpan<MeshPart> parts = meshes.GetParts(mesh);
        ref readonly MeshBuffers buffers = ref meshes.GetBuffers(mesh);
        return _structures!.GetShared(mesh, 0, parts[0], buffers);
    }

    public void Dispose()
    {
        if (_structures != null)
        {
            _structures.Dispose();
        }

        _renderer.Dispose();
    }
}
