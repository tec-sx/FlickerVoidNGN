using System;
using Straylight.Engine.Managers.Graphics.Rendering.Geometry;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.AccelerationStructures;
using Straylight.Engine.Managers.Graphics.Meshes;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Geometry;

public sealed class MeshStructuresTests : IDisposable
{
    private readonly MeshStructuresTestsBuilder _builder = new MeshStructuresTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void KeepsAStructureNoDrawUsesAnyMoreForTheMeshsReturn()
    {
        MeshStructures structures = _builder.Build();
        MeshHandle mesh = _builder.AddMesh();
        structures.Begin();
        GpuAccelerationStructure first = _builder.Use(mesh);
        structures.ReleaseUnused();
        int built = structures.Built;

        structures.Begin();
        structures.ReleaseUnused();
        int unused = structures.UnusedCount;
        long bytes = structures.UnusedBytes;
        structures.Begin();
        GpuAccelerationStructure back = _builder.Use(mesh);
        structures.ReleaseUnused();

        built.Should().Be(1);
        unused.Should().Be(1, "the frame without the mesh keeps its structure");
        bytes.Should().Be(first.Size);
        back.Should().BeSameAs(first);
        structures.Built.Should().Be(0, "the mesh came back to the structure it left");
        structures.UnusedCount.Should().Be(0);
    }

    [Fact]
    public void ReleasesTheLongestUnusedFirstOnceTheUnusedPassTheBudget()
    {
        MeshStructures structures = _builder.Build();
        MeshHandle oldest = _builder.AddMesh();
        MeshHandle newer = _builder.AddMesh();
        MeshHandle used = _builder.AddMesh();
        structures.Begin();
        _builder.Use(oldest);
        GpuAccelerationStructure kept = _builder.Use(newer);
        _builder.Use(used);
        structures.ReleaseUnused();
        structures.Begin();
        _builder.Use(newer);
        _builder.Use(used);
        structures.ReleaseUnused();

        structures.Budget = kept.Size;
        structures.Begin();
        _builder.Use(used);
        structures.ReleaseUnused();
        int unused = structures.UnusedCount;
        structures.Begin();
        GpuAccelerationStructure newerBack = _builder.Use(newer);
        int builtForNewer = structures.Built;
        _builder.Use(oldest);
        _builder.Use(used);
        structures.ReleaseUnused();

        unused.Should().Be(1, "the budget holds one of the two unused");
        newerBack.Should().BeSameAs(kept, "the one unused for the shorter time stayed");
        builtForNewer.Should().Be(0);
        structures.Built.Should().Be(1, "the longest unused was released and is built again");
    }

    [Fact]
    public void KeepsNothingUnusedWithoutABudget()
    {
        MeshStructures structures = _builder.Build();
        MeshHandle mesh = _builder.AddMesh();
        structures.Budget = 0;
        structures.Begin();
        _builder.Use(mesh);
        structures.ReleaseUnused();

        structures.Begin();
        structures.ReleaseUnused();
        int unused = structures.UnusedCount;
        structures.Begin();
        _builder.Use(mesh);
        structures.ReleaseUnused();

        unused.Should().Be(0);
        structures.Built.Should().Be(1, "as before the budget: a mesh that comes back is built again");
    }
}
