using System.Numerics;
using System.Text.Json;

using FlickerVoid.Editor.Assets.BlendSpaces;
using FlickerVoid.Engine.Animation.BlendSpaces;
using FlickerVoid.Engine.Animation.Serialization;

namespace FlickerVoid.Editor.Assets.Tests.BlendSpaces;

public sealed class BlendSpaceToolViewModelTests : IDisposable
{
    private readonly BlendSpaceToolViewModelTestsBuilder _builder = new();

    [Fact]
    public void TheAxesExamplesAndFacesShowAsBuilt()
    {
        BlendSpaceToolViewModel space = _builder.WithLocomotion().Open();

        space.Problem.Should().BeEmpty();
        space.Name.Should().Be("Locomotion");
        space.Axes.Select(static axis => (axis.Name, axis.Minimum, axis.Maximum)).Should().Equal(("Turn.Speed", -180f, 180f), ("Move.Speed", 0f, 4.6f));
        space.Examples.Select(static example => example.Name).Should().Equal("Idle", "Walk", "TurnLeft", "TurnRight", "Run");
        space.Examples[1].Position.Should().Be(new Vector2(0, 1.4f));
        space.Faces.Count.Should().Be(space.FaceCount * 3);
        space.FaceCount.Should().BeGreaterThan(2);
    }

    [Fact]
    public void TheCursorWeighsTheExamplesAroundIt()
    {
        BlendSpaceToolViewModel space = _builder.WithLocomotion().Open();

        space.Cursor = new Vector2(0, 1.4f);

        space.Weights[1].Should().BeApproximately(1, 1e-4f);
        space.Cursor = new Vector2(0, 3);
        space.Weights.Sum().Should().BeApproximately(1, 1e-4f);
        space.Weights[1].Should().BeGreaterThan(0);
        space.Weights[4].Should().BeGreaterThan(0);
        space.CursorText.Should().Be("0 Turn.Speed · 3.00 Move.Speed");
    }

    [Fact]
    public void ExamplesAreMovedAddedAndRemovedInTheFile()
    {
        BlendSpaceToolViewModel space = _builder.WithClip("Animations/Jog.fvclip").WithLocomotion().Open();

        space.MoveExample(1, new Vector2(10, 1.3f));
        space.AddExample("Animations/Jog.fvclip", new Vector2(0, 3));
        space.RemoveExample(2);

        BlendSpaceFile file = Read();
        file.Examples.Select(static example => example.Clip).Should().Equal(
            "Animations/Idle.fvclip", "Animations/Walk.fvclip", "Animations/TurnRight.fvclip", "Animations/Run.fvclip", "Animations/Jog.fvclip");
        file.Examples[1].Position.Should().Equal(10, 1.3f);
        file.Examples[4].Position.Should().Equal(0, 3);
        space.Examples.Should().HaveCount(5);
        space.Selected!.Name.Should().Be("Jog", "an example added is chosen");
    }

    [Fact]
    public void TheChosenExamplesPlaceIsEditedAndItIsRemovedFromTheTab()
    {
        BlendSpaceToolViewModel space = _builder.WithLocomotion().Open();
        space.Selected = space.Examples[4];

        space.SelectedY = 5;

        Read().Examples[4].Position.Should().Equal(0, 5);
        space.Selected!.Name.Should().Be("Run");
        space.RemoveSelectedCommand.Execute(null);
        Read().Examples.Should().HaveCount(4);
    }

    [Fact]
    public void ManualFacesWriteTheTrianglesAndAutoTakesThemAway()
    {
        BlendSpaceToolViewModel space = _builder.WithLocomotion().Open();
        int faces = space.FaceCount;

        space.IsManualFaces = true;

        Read().Faces.Should().HaveCount(faces);
        space.IsManualFaces = false;
        Read().Faces.Should().BeNull();
    }

    public void Dispose() => _builder.Dispose();

    private BlendSpaceFile Read()
    {
        byte[] bytes = _builder.Content.Read(BlendSpaceToolViewModelTestsBuilder.Locomotion);
        return JsonSerializer.Deserialize(bytes, AnimationJsonContext.Default.BlendSpaceFile)!;
    }
}
