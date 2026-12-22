using System.Numerics;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Editor.Core.Tests.Architect;

public sealed class OpeningOverlayTests
{
    private readonly OpeningOverlayTestsBuilder _builder = new OpeningOverlayTestsBuilder();

    [Fact]
    public void DrawsADoorWithItsHingesSwingAndHandle()
    {
        _builder.Begin().Should().BeTrue();
        _builder.Builder.Begin(_builder.Camera, 480);

        _builder.Overlay.Draw(_builder.Builder, _builder.Camera.Position, Vector4.One, 2, true, false, false);

        _builder.Builder.Vertices.Length.Should().BeGreaterThan(200, "outlines, hinges, the swing's arc and the handle");
    }

    [Fact]
    public void DrawsTheFramesOuterEdgeSoItShowsBeforeTheOpeningIsPlaced()
    {
        _builder.Door.Frame = 0;
        _builder.Begin();
        _builder.Builder.Begin(_builder.Camera, 480);
        _builder.Overlay.Draw(_builder.Builder, _builder.Camera.Position, Vector4.One, 2, false, false, false);
        int without = _builder.Builder.Vertices.Length;
        _builder.Door.Frame = 0.1f;
        _builder.Begin();
        _builder.Builder.Begin(_builder.Camera, 480);

        _builder.Overlay.Draw(_builder.Builder, _builder.Camera.Position, Vector4.One, 2, false, false, false);

        _builder.Builder.Vertices.Length.Should().BeGreaterThan(without, "the frame's outer edge is drawn round the opening");
    }

    [Fact]
    public void DragsTheHandleInFromTheFreeEdgeAndUpFromTheFoot()
    {
        _builder.Begin();
        Ray ray = new Ray(new Vector3(3.4f, 1.3f, -5), Vector3.UnitZ);

        bool moved = _builder.Overlay.DragHandle(_builder.Door.Door!, ray, true);

        moved.Should().BeTrue();
        _builder.Door.Door!.HandleInset.Should().BeApproximately(0.2f, 1e-4f);
        _builder.Door.Door.HandleHeight.Should().BeApproximately(1.3f, 1e-4f);
    }
}
