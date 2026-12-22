using System;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Tests;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Editor.Core.Tests.Meshes;

[Collection(GameCollection.Name)]
public sealed class MeshModeTests : IDisposable
{
    private readonly MeshModeTestsBuilder _builder = new MeshModeTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AnEditKeepsTheRowsOtherFieldsAndIsUndoneInOneStep()
    {
        using MeshMode mode = _builder.Enter();
        mode.MeshSelection.SelectFaces(new int[] { 0 });

        bool done = mode.ExtrudeMesh(0.25f);
        JsonNode? row = _builder.Find("Block").Entry["solid"];
        int points = row!["points"]!.AsArray().Count;
        string material = row["material"]!.GetValue<string>();
        bool boxGone = row["box"] is null;
        _builder.Scene.History.Undo();

        done.Should().BeTrue();
        points.Should().Be(12);
        material.Should().Be("Stone");
        boxGone.Should().BeTrue("the edited solid is written as points and faces");
        _builder.Find("Block").Entry["solid"]!["box"].Should().NotBeNull();
        mode.Solid.Points.Count.Should().Be(8, "the mode follows the undone row");
    }

    [Fact]
    public void AnEditIsShownAtOnce()
    {
        using MeshMode mode = _builder.Enter();
        mode.MeshSelection.SelectFaces(new int[] { 2 });

        mode.ExtrudeMesh(0.5f);
        _builder.Scene.ShowChanges();
        Bounds box;
        bool shown = _builder.Scene.View.TryGetMeshBox("0000000000000003", out box);

        shown.Should().BeTrue();
        box.Max.Y.Should().BeApproximately(1.5f, 1e-4f);
    }

    [Fact]
    public void ASolidFromAFileIsNotEnteredHere()
    {
        JsonNode? row = JsonNode.Parse("{ \"file\": \"Solids/Rock.slsolid\" }");
        string problem;

        SolidMesh? solid = SolidRow.Read(row, out problem);

        solid.Should().BeNull();
        problem.Should().NotBeEmpty();
    }
}
