using FlickerVoid.EditorLegacy.Assets.Characters;
using FlickerVoid.EditorLegacy.Assets.Tests.Characters.Prototypes;
using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Characters;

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
    public void TurningTurnsTheBodyAndKeepsItInsideAWidePreview()
    {
        NewCharacterViewModel popover = Open();
        popover.ChooseKind(PrototypeKind.Quadruped);
        popover.Aspect = 2.2f;
        popover.IsPlaying = false;
        popover.Tick(0);
        IReadOnlyList<SketchBone> side = popover.Sketch;
        popover.Turns = true;

        for (int step = 0; step < 60; step++)
        {
            popover.Tick(0.1f);
            foreach (SketchBone bone in popover.Sketch)
            {
                bone.From.X.Should().BeInRange(0, 1);
                bone.From.Y.Should().BeInRange(0, 1);
                bone.To.X.Should().BeInRange(0, 1);
                bone.To.Y.Should().BeInRange(0, 1);
            }
        }

        popover.Sketch.Should().NotEqual(side);
    }

    [Fact]
    public void AKindWithoutItsSkeletonSaysSoAndCannotBeCreated()
    {
        NewCharacterViewModel popover = Open();
        File.Delete(_builder.Content.GetFullPath("Engine/Animation/Quadruped.fvskeleton"));

        popover.ChooseKind(PrototypeKind.Quadruped);

        popover.Problem.Should().Contain("Engine/Animation/Quadruped.fvskeleton");
        popover.Takes.Should().BeEmpty();
        popover.Sketch.Should().BeEmpty();
        popover.CreateCommand.CanExecute(null).Should().BeFalse();
        popover.ChooseKind(PrototypeKind.Humanoid);
        popover.Problem.Should().BeEmpty();
        popover.CreateCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public void ChoosingAKindShowsItsSettings()
    {
        NewCharacterViewModel popover = Open();
        List<string?> changed = [];
        popover.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        popover.ChooseKind(PrototypeKind.Quadruped);

        popover.Height.Should().BeApproximately(0.55f, 1e-4f);
        changed.Should().Contain(name => string.IsNullOrEmpty(name) || name == nameof(NewCharacterViewModel.Height));
    }

    [Fact]
    public void AVolantPreviewsItsFlightAndNamesItsTakesInWords()
    {
        NewCharacterViewModel popover = Open();

        popover.ChooseKind(PrototypeKind.Volant);

        popover.PreviewTake!.Name.Should().Be("Fly");
        popover.Takes.Single(static take => take.Name == "TakeOff").Label.Should().Be("Take off");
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
    public void CreateNumbersANameWhoseModelOrClipsAreThereAlready()
    {
        _builder.Content.CreateFolder("Characters");
        _builder.Content.CreateFolder("Animations");
        _builder.Content.CreateFolder("Animations/Fox");
        _builder.Content.Write("Characters/Hero.glb", [1, 2, 3]);
        _builder.Content.Write("Animations/Fox/Walk.fvclip", "{}"u8.ToArray());
        NewCharacterViewModel hero = Open();
        hero.Name = "Hero";
        NewCharacterViewModel fox = Open();
        fox.Name = "Fox";
        List<string?> created = [];
        hero.Closed += created.Add;
        fox.Closed += created.Add;

        hero.Create();
        fox.Create();

        created.Should().Equal("Characters/Hero 2.fvcharacter", "Characters/Fox 2.fvcharacter");
        _builder.ReadBytes("Characters/Hero.glb").Should().Equal(1, 2, 3);
        _builder.ReadBytes("Animations/Fox/Walk.fvclip").Should().Equal("{}"u8.ToArray());
        _builder.Exists("Animations/Fox 2/Walk.fvclip").Should().BeTrue();
    }

    [Theory]
    [InlineData("Hero/Two", "")]
    [InlineData(".Hero", "")]
    [InlineData("Hero", "../Out")]
    [InlineData("Hero", "Motion//Hero")]
    [InlineData("Hero", "Motion")]
    public void ANameOrClipsFolderThatCantHoldItCannotBeCreated(string name, string clips)
    {
        _builder.Content.CreateFolder("Motion");
        _builder.Content.Write("Motion/Walk.fvclip", "{}"u8.ToArray());
        NewCharacterViewModel popover = Open();

        popover.Name = name;
        if (clips.Length > 0)
        {
            popover.ClipsIn = clips;
        }

        popover.Problem.Should().NotBeEmpty();
        popover.CreateCommand.CanExecute(null).Should().BeFalse();
        popover.Name = "Hero";
        popover.ClipsIn = "Motion/Hero";
        popover.Problem.Should().BeEmpty();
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
