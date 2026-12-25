using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Tests;

namespace Straylight.Editor.Core.Tests.Meshes;

[Collection(GameCollection.Name)]
public sealed class MeshTransformBarTests : IDisposable
{
    private readonly MeshModeTestsBuilder _builder = new MeshModeTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void EachToolStartsFromItsNeutralValues()
    {
        MeshTransformBar bar = new MeshTransformBar();
        bar.Tool = MeshTransformTool.Scale;

        bar.Values.Should().Be(Vector3.One);
        bar.Tool = MeshTransformTool.Rotate;
        bar.Values.Should().Be(Vector3.Zero);
    }

    [Fact]
    public void AppliesTheTypedOffsetToTheSelectionAndGoesBackToNeutral()
    {
        using MeshMode mode = _builder.Enter();
        mode.SetElement(MeshElement.Point);
        mode.MeshSelection.Select(MeshHit.OfPoint(0), false);
        float before = mode.Solid.Points[0].X;
        MeshTransformBar bar = new MeshTransformBar();
        bar.Tool = MeshTransformTool.Move;
        bar.Values = new Vector3(0.5f, 0, 0);

        bool done = bar.Apply(mode);

        done.Should().BeTrue();
        mode.Solid.Points[0].X.Should().BeApproximately(before + 0.5f, 1e-5f);
        JsonNode? row = _builder.Find("Block").Entry["solid"];
        row!["points"]![0]![0]!.GetValue<float>().Should().BeApproximately(before + 0.5f, 1e-5f);
        bar.Values.Should().Be(Vector3.Zero);
    }

    [Fact]
    public void WithNothingSelectedItKeepsTheTypedValues()
    {
        using MeshMode mode = _builder.Enter();
        MeshTransformBar bar = new MeshTransformBar();
        bar.Tool = MeshTransformTool.Rotate;
        bar.Values = new Vector3(0, 90, 0);

        bool done = bar.Apply(mode);

        done.Should().BeFalse();
        bar.Values.Should().Be(new Vector3(0, 90, 0));
    }
}
