using Straylight.Engine.Graphics.AccelerationStructures;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering.Geometry;

namespace Straylight.Engine.Graphics.Tests.Rendering.Geometry;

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
        _builder.Begin();
        _builder.Use(mesh);
        _builder.End();
        int built = structures.Built;
        _builder.Begin();
        GpuAccelerationStructure? first = _builder.Use(mesh);
        _builder.End();

        _builder.Begin();
        _builder.End();
        int unused = structures.UnusedCount;
        long bytes = structures.UnusedBytes;
        _builder.Begin();
        GpuAccelerationStructure? back = _builder.Use(mesh);
        _builder.End();

        built.Should().Be(1);
        unused.Should().Be(1, "the frame without the mesh keeps its structure");
        bytes.Should().Be(first!.Size);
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
        _builder.Begin();
        _builder.Use(oldest);
        _builder.Use(newer);
        _builder.Use(used);
        _builder.End();
        _builder.Begin();
        GpuAccelerationStructure? kept = _builder.Use(newer);
        _builder.Use(used);
        _builder.End();

        structures.Budget = kept!.Size;
        _builder.Begin();
        _builder.Use(used);
        _builder.End();
        int unused = structures.UnusedCount;
        _builder.Begin();
        GpuAccelerationStructure? newerBack = _builder.Use(newer);
        int builtForNewer = structures.Built;
        _builder.Use(oldest);
        _builder.Use(used);
        _builder.End();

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
        _builder.Begin();
        _builder.Use(mesh);
        _builder.End();

        _builder.Begin();
        _builder.End();
        int unused = structures.UnusedCount;
        _builder.Begin();
        _builder.Use(mesh);
        _builder.End();

        unused.Should().Be(0);
        structures.Built.Should().Be(1, "as before the budget: a mesh that comes back is built again");
    }

    [Fact]
    public void KeepsNothingOfAMeshThatIsGoneOrHasOtherContents()
    {
        MeshStructures structures = _builder.Build();
        MeshHandle gone = _builder.AddMesh();
        MeshHandle changed = _builder.AddMesh();
        MeshHandle still = _builder.AddMesh();
        _builder.Begin();
        GpuAccelerationStructure? kept = _builder.Use(still);
        _builder.Use(gone);
        _builder.UsePosed(7, gone);
        _builder.Use(changed);
        _builder.End();

        _builder.Remove(gone);
        _builder.Change(changed);
        _builder.Begin();
        _builder.End();

        structures.UnusedCount.Should().Be(1, "no draw can use the others again, however large the budget");
        structures.UnusedBytes.Should().BeLessThanOrEqualTo(kept!.Size);
    }

    [Fact]
    public void KeepsNothingOfAPosedRowThatIsNotDrawnAnyMore()
    {
        MeshStructures structures = _builder.Build();
        MeshHandle mesh = _builder.AddMesh();
        _builder.Begin();
        _builder.Use(mesh);
        _builder.UsePosed(7, mesh);
        _builder.End();

        _builder.Begin();
        _builder.Use(mesh);
        _builder.End();

        structures.UnusedCount.Should().Be(0, "the row may never come back, and stands otherwise when it does");
    }

    [Fact]
    public void LeavesWhatIsOverTheLimitForTheFramesToCome()
    {
        MeshStructures structures = _builder.Build();
        MeshHandle first = _builder.AddMesh();
        MeshHandle second = _builder.AddMesh();
        MeshHandle third = _builder.AddMesh();
        structures.BuildLimit = 2 * MeshStructures.SmallestBuild;

        _builder.Begin();
        GpuAccelerationStructure? firstBuilt = _builder.Use(first);
        GpuAccelerationStructure? secondBuilt = _builder.UsePosed(7, second);
        GpuAccelerationStructure? thirdBuilt = _builder.Use(third);
        GpuAccelerationStructure? posed = _builder.UsePosed(8, third);
        _builder.End();
        int waiting = structures.Waiting;
        _builder.Begin();
        GpuAccelerationStructure? thirdNext = _builder.Use(third);
        GpuAccelerationStructure? posedNext = _builder.UsePosed(8, third);
        _builder.End();

        firstBuilt.Should().NotBeNull();
        secondBuilt.Should().NotBeNull();
        thirdBuilt.Should().BeNull("the frame builds two");
        posed.Should().BeNull();
        waiting.Should().Be(2);
        thirdNext.Should().NotBeNull();
        posedNext.Should().NotBeNull();
        structures.Waiting.Should().Be(0);
    }

    [Fact]
    public void BuildsAStructureOverTheLimitAlone()
    {
        MeshStructures structures = _builder.Build();
        MeshHandle large = _builder.AddMesh();
        MeshHandle other = _builder.AddMesh();
        structures.BuildLimit = 1;

        _builder.Begin();
        GpuAccelerationStructure? largeBuilt = _builder.Use(large);
        GpuAccelerationStructure? otherBuilt = _builder.Use(other);
        _builder.End();

        largeBuilt.Should().NotBeNull("else it would never be traced");
        otherBuilt.Should().BeNull();
    }

    [Fact]
    public void KeepsAStillMeshInTheLeastMemoryItNeedsAndAPosedOneAsItWasBuilt()
    {
        _builder.Build();
        MeshHandle mesh = _builder.AddMesh();
        _builder.Begin();
        GpuAccelerationStructure? built = _builder.Use(mesh);
        GpuAccelerationStructure? posed = _builder.UsePosed(7, mesh);
        long size = built!.Size;
        _builder.End();

        _builder.Begin();
        GpuAccelerationStructure? next = _builder.Use(mesh);
        GpuAccelerationStructure? posedNext = _builder.UsePosed(7, mesh);
        _builder.End();
        _builder.Begin();
        GpuAccelerationStructure? later = _builder.Use(mesh);
        _builder.End();

        next.Should().NotBeSameAs(built);
        next!.Size.Should().BeLessThanOrEqualTo(size, "lavapipe needs all it asks for, other drivers about half");
        later.Should().BeSameAs(next, "it is copied once");
        posedNext.Should().BeSameAs(posed, "a refit needs the room it was built with");
    }

    [Fact]
    public void KeepsTheStructureOfAMeshThatChangedBeforeItWasCopied()
    {
        _builder.Build();
        MeshHandle mesh = _builder.AddMesh();
        _builder.Begin();
        _builder.Use(mesh);
        _builder.End();
        _builder.Change(mesh);
        _builder.Begin();
        GpuAccelerationStructure? changed = _builder.Use(mesh);
        long size = changed!.Size;
        _builder.End();

        _builder.Begin();
        GpuAccelerationStructure? copied = _builder.Use(mesh);
        _builder.End();

        copied.Should().NotBeSameAs(changed);
        copied!.Size.Should().BeLessThanOrEqualTo(size);
    }
}
