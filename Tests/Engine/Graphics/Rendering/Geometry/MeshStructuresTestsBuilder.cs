using System.Numerics;
using Straylight.Engine.Graphics.AccelerationStructures;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering.Geometry;

namespace Straylight.Engine.Graphics.Tests.Rendering.Geometry;

/// <summary>Builds the ray structures of mesh parts on a device with ray queries, with floor meshes to trace.</summary>
internal sealed class MeshStructuresTestsBuilder : IDisposable
{
    private readonly RendererTestsBuilder _renderer = new RendererTestsBuilder();
    private MeshStructures? _structures;
    private CommandList? _commands;
    private readonly List<Mesh> _meshes = new List<Mesh>();

    /// <summary>Skips the test where the device has no ray queries.</summary>
    public MeshStructures Build()
    {
        _renderer.Build();
        _renderer.TraceRays();
        _structures = new MeshStructures(_renderer.Graphics.Device, _renderer.Graphics.Meshes, 1);
        _commands = _renderer.Graphics.Device.CreateCommandList();
        return _structures;
    }

    /// <summary>Starts a frame, the one before having run.</summary>
    public void Begin()
    {
        _commands!.Begin();
        _structures!.Begin(_commands, 0);
    }

    /// <summary>Ends the frame: records its builds, releases what is unused over the budget and waits for the GPU.</summary>
    public void End()
    {
        _structures!.ReleaseUnused();
        _structures.Record(_commands!);
        _commands!.End();
        _renderer.Graphics.Device.Submit(_commands);
        _renderer.Graphics.Device.WaitIdle();
    }

    public MeshHandle AddMesh()
    {
        MeshData data = RendererTestsBuilder.MakeFloor(false, Vector4.One);
        Mesh mesh = _renderer.Graphics.Meshes.Add("Floor" + _meshes.Count, data);
        _meshes.Add(mesh);
        return mesh.Handle;
    }

    /// <summary>Gives the mesh its vertices again, as an edit does.</summary>
    public void Change(MeshHandle mesh)
    {
        MeshData data = RendererTestsBuilder.MakeFloor(false, Vector4.One);
        Mesh changed = _meshes.Find(each => each.Handle == mesh)!;
        _renderer.Graphics.Meshes.Update(changed, data);
    }

    public void Remove(MeshHandle mesh)
    {
        Mesh removed = _meshes.Find(each => each.Handle == mesh)!;
        removed.Dispose();
    }

    /// <summary>Uses the mesh's first part this frame, as a draw of it does.</summary>
    public GpuAccelerationStructure? Use(MeshHandle mesh)
    {
        MeshTable meshes = _renderer.Graphics.Meshes;
        ReadOnlySpan<MeshPart> parts = meshes.GetParts(mesh);
        ref readonly MeshPlace place = ref meshes.GetPlace(mesh);
        return _structures!.GetShared(mesh, 0, parts[0], place);
    }

    /// <summary>Uses the mesh's first part as the row of that id poses it, its own vertices standing in for the posed ones.</summary>
    public GpuAccelerationStructure? UsePosed(int id, MeshHandle mesh)
    {
        MeshTable meshes = _renderer.Graphics.Meshes;
        ReadOnlySpan<MeshPart> parts = meshes.GetParts(mesh);
        ref readonly MeshPlace place = ref meshes.GetPlace(mesh);
        return _structures!.GetPosed(id, mesh, 0, parts[0], place.Vertices, place);
    }

    public void Dispose()
    {
        if (_structures != null)
        {
            _structures.Dispose();
            _commands!.Dispose();
        }

        _renderer.Dispose();
    }
}
