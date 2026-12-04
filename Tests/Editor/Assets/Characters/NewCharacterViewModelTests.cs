using FlickerVoid.Editor.Assets.Characters;
using FlickerVoid.Editor.Assets.Tests.Characters.Prototypes;
using FlickerVoid.Engine.Animation.Characters;

namespace FlickerVoid.Editor.Assets.Tests.Characters;

public sealed class NewCharacterViewModelTests : IDisposable
{
    private readonly PrototypeCharacterTestsBuilder _builder = new();

    [Fact]
    public void OpensOnAHumanoidWalkingWithTheMockupsDefaults()
    {
        NewCharacterViewModel popover = Open();

        popover.Kind.Should().Be(PrototypeKind.Humanoid);
        popover.Name.Should().Be("New Humanoid");
        popover.FolderName.Should().Be("Characters");
        popover.Height.Should().Be(1.78f);
        popover.Weight.Should().Be(74);
        popover.ClipsIn.Should().Be("Animations/New Humanoid");
        popover.Takes.Select(static take => take.Name).Should().Equal("Idle", "Walk", "Run");
        popover.Takes[1].Detail.Should().MatchRegex(@"^\d\.\d m/s$");
        popover.Takes[0].Detail.Should().Be("2.40 s");
        popover.PreviewTake!.Name.Should().Be("Walk");
        popover.SkeletonSummary.Should().StartWith("Humanoid, ");
    }

    [Fact]
    public void EachKindHasItsOwnSettingsAndTakes()
    {
        NewCharacterViewModel popover = Open();
        popover.Height = 2;

        popover.ChooseKind(PrototypeKind.Volant);
        popover.WingSpan.Should().Be(1.6f);
        popover.HasFourLegs.Should().BeFalse();
        popover.Takes.Should().HaveCount(7);
        popover.Name.Should().Be("New Volant");
        popover.ChooseKind(PrototypeKind.Humanoid);

        popover.Height.Should().Be(2);
    }

    [Fact]
    public void ANameTypedIsKeptAndTheClipsFolderFollowsIt()
    {
        NewCharacterViewModel popover = Open();

        popover.Name = "Hound";
        popover.ChooseKind(PrototypeKind.Quadruped);

        popover.Name.Should().Be("Hound");
        popover.ClipsIn.Should().Be("Animations/Hound");
    }

    [Fact]
    public void ChangingASettingMakesTheBodyAgain()
    {
        NewCharacterViewModel popover = Open();
        popover.ChooseKind(PrototypeKind.Quadruped);
        int bones = popover.Sketch.Count;

        popover.TailSegments = 2;

        popover.Sketch.Count.Should().BeLessThan(bones);
        popover.SkeletonSummary.Should().StartWith("Quadruped, ");
    }

    [Fact]
    public void ThePreviewKeepsTheBodyInsideItAsItPlays()
    {
        NewCharacterViewModel popover = Open();
        popover.ChooseKind(PrototypeKind.Volant);
        popover.PreviewTake = popover.Takes.Single(static take => take.Name == "Fly");

        for (int step = 0; step < 40; step++)
        {
            popover.Tick(0.05f);
            foreach (SketchBone bone in popover.Sketch)
            {
                bone.From.X.Should().BeInRange(0, 1);
                bone.From.Y.Should().BeInRange(0, 1);
                bone.To.X.Should().BeInRange(0, 1);
                bone.To.Y.Should().BeInRange(0, 1);
            }
        }
    }

    [Fact]
    public void PausedThePreviewHoldsStill()
    {
        NewCharacterViewModel popover = Open();
        popover.Tick(0.1f);
        popover.TogglePlaying();
        IReadOnlyList<SketchBone> held = popover.Sketch;

        popover.Tick(0.3f);

        popover.Sketch.Should().Equal(held);
    }

    [Fact]
    public void CreateWritesTheCharacterWithoutTheTakesLeftOut()
    {
        NewCharacterViewModel popover = Open();
        string? created = null;
        popover.Closed += path => created = path;
        popover.Takes.Single(static take => take.Name == "Run").IsIncluded = false;

        popover.Create();

        created.Should().Be("Characters/New Humanoid.fvcharacter");
        popover.TakeCount.Should().Be(2);
        _builder.Read(created!).Prototype!.Skipped.Should().Equal("Run");
        _builder.Exists("Animations/New Humanoid/Walk.fvclip").Should().BeTrue();
        _builder.Exists("Animations/New Humanoid/Run.fvclip").Should().BeFalse();
    }

    [Fact]
    public void CreateNumbersANameAlreadyTaken()
    {
        Open().Create();
        NewCharacterViewModel second = Open();
        string? created = null;
        second.Closed += path => created = path;

        second.Create();

        created.Should().Be("Characters/New Humanoid 2.fvcharacter");
    }

    [Fact]
    public void CancelWritesNothing()
    {
        NewCharacterViewModel popover = Open();
        bool closed = false;
        popover.Closed += path => closed = path is null;

        popover.Cancel();

        closed.Should().BeTrue();
        _builder.Exists("Characters/New Humanoid.fvcharacter").Should().BeFalse();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private NewCharacterViewModel Open()
    {
        _builder.Content.CreateFolder("Characters");
        return new NewCharacterViewModel(_builder.Content, "Characters");
    }
}
