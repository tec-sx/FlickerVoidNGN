using System.Numerics;
using System.Text.Json;

using FlickerVoid.EditorLegacy.Assets.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Serialization;

namespace FlickerVoid.EditorLegacy.Assets.Tests.BlendSpaces;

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
    public void ASpaceOfOneAxisHasAFirstAxisAndNoSecond()
    {
        _builder.WithClip("Animations/Idle.fvclip").WithClip("Animations/Walk.fvclip").WithText("""
            { "axes": [ { "name": "Speed", "measure": "speed" } ],
              "examples": [ { "clip": "Animations/Idle.fvclip", "position": [0] }, { "clip": "Animations/Walk.fvclip", "position": [1.4] } ] }
            """);

        BlendSpaceToolViewModel space = _builder.Open();

        space.FirstAxis!.Name.Should().Be("Speed");
        space.SecondAxis.Should().BeNull();
        space.HasSecondAxis.Should().BeFalse();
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

    [Fact]
    public void ManualFacesLeaveOutTheFacesThroughACopyOfABackExample()
    {
        BlendSpaceToolViewModel space = _builder.WithDirections().Open();
        space.Examples.Should().Contain(static example => example.IsCopy);

        space.IsManualFaces = true;

        Read().Faces.Should().NotBeEmpty().And.OnlyContain(static face => face.All(static corner => corner < 5));
        space.Problem.Should().BeEmpty();
    }

    [Fact]
    public void RemovingAnExampleDropsTheManualFacesThroughItAndRenumbersTheRest()
    {
        BlendSpaceToolViewModel space = _builder.WithLocomotion().Open();
        space.IsManualFaces = true;
        List<int[]> before = Read().Faces!;
        int[][] kept = [.. before.Where(static face => !face.Contains(2))];

        space.RemoveExample(2);

        List<int[]> faces = Read().Faces!;
        faces.Should().HaveCount(kept.Length);
        faces.Should().OnlyContain(static face => face.All(static corner => corner < 4));
        faces[0].Should().Equal(kept[0].Select(static corner => corner > 2 ? corner - 1 : corner));
        space.Problem.Should().BeEmpty();
    }

    [Fact]
    public void MovingOrAddingAnExampleKeepsItsPlaceOnTheThirdAxis()
    {
        BlendSpaceToolViewModel space = _builder.WithLean().Open();

        space.MoveExample(1, new Vector2(10, 2));
        space.AddExample("Animations/Idle.fvclip", new Vector2(0, 3));

        BlendSpaceFile file = Read();
        file.Examples[1].Position.Should().Equal(10, 2, 0.5f);
        file.Examples[2].Position.Should().Equal(0, 3, -1);
    }

    [Theory]
    [InlineData("[ 1, 2 ]")]
    [InlineData("""{ "examples": [ { "clip": "Animations/Idle.fvclip", "position": ["far", 0] } ] }""")]
    [InlineData("""{ "axes": "speed" }""")]
    public void AFileOfTheWrongShapeIsReportedAsUnreadable(string text)
    {
        _builder.WithText(text);

        Func<BlendSpaceToolViewModel> opening = _builder.Open;

        opening.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void TheAxesParametersAndRangesAreEditedInTheFile()
    {
        BlendSpaceToolViewModel space = _builder.WithLocomotion().Open();

        space.Axes[0].Name = "Turn.Rate";
        space.Axes[1].Maximum = 6;
        space.Axes[1].Minimum = -1;

        BlendSpaceFile file = Read();
        file.Axes.Select(static axis => axis.Name).Should().Equal("Turn.Rate", "Move.Speed");
        file.Axes[1].Minimum.Should().Be(-1);
        file.Axes[1].Maximum.Should().Be(6);
        space.Axes[1].Maximum.Should().Be(6);
        space.Axes.Select(static axis => axis.Label).Should().Equal("X", "Y");
        space.ParameterNames.Should().Contain(["Turn.Rate", "Move.Speed", "Speed"]);
    }

    [Fact]
    public void TheChosenExamplesRateAndMeasureAreEditedInTheFile()
    {
        BlendSpaceToolViewModel space = _builder.WithMeasuredLocomotion().Open();
        space.Selected = space.Examples[1];

        space.SelectedRate = 1.5;

        Read().Examples[1].Rate.Should().Be(1.5f);
        space.Selected!.Name.Should().Be("Walk");
        space.SelectedRate.Should().Be(1.5);
        space.CanMeasure.Should().BeTrue();
        space.IsSelectedMeasured.Should().BeFalse();
        space.IsSelectedMeasured = true;
        Read().Examples[1].Position.Should().BeEmpty();
        space.MeasureAllCommand.Execute(null);
        Read().Examples.Should().OnlyContain(static example => example.Position.Count == 0);
    }

    [Fact]
    public void TheBlendCardsGridSyncPhasesAndRootMotionAreEditedInTheFile()
    {
        BlendSpaceToolViewModel space = _builder.WithLocomotion().Open();

        space.GridX.Should().Be(24);
        space.SyncIndex.Should().Be(1, "time is the default sync");
        space.PhasesSource.Should().Be("Footsteps");
        space.RootMotionIndex.Should().Be(2, "every clip leaves its root motion in its pose");
        space.GridX = 32;
        space.GridY = 16;
        space.SyncIndex = 0;
        space.PhasesSource = "Foot.";
        space.RootMotionIndex = 1;

        BlendSpaceFile file = Read();
        file.Grid.Should().Equal(32, 16);
        file.Sync.Should().Be(BlendSpaceSync.Phase);
        file.Phases.Should().Be("Foot.");
        file.RootMotion.Should().Be(RootMotionMode.Animation);
        space.PhaseChoices.Should().StartWith("Footsteps");
        space.TriangulateCommand.Should().NotBeNull();
    }

    [Fact]
    public void BeyondTheFastestExampleItShowsExtrapolatedAtTheTopOfTheSpeedRange()
    {
        using BlendSpaceToolViewModelTestsBuilder other = new();
        BlendSpaceToolViewModel space = _builder.WithMeasuredLocomotion().Open();
        BlendSpaceToolViewModel plain = other.WithLocomotion().Open();

        space.Extrapolated.Should().NotBeNull();
        space.Extrapolated!.Name.Should().Be("Run");
        space.Extrapolated.Position.Should().Be(new Vector2(0, 6));
        plain.Extrapolated.Should().BeNull();
    }

    public void Dispose() => _builder.Dispose();

    private BlendSpaceFile Read()
    {
        byte[] bytes = _builder.Content.Read(BlendSpaceToolViewModelTestsBuilder.Locomotion);
        return JsonSerializer.Deserialize(bytes, AnimationJsonContext.Default.BlendSpaceFile)!;
    }
}
