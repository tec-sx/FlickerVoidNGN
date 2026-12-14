using System.Numerics;

using FlickerVoid.EditorLegacy.Core.Setups.Timelines;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

using static FlickerVoid.EditorLegacy.Core.Tests.Setups.Timelines.SceneTimelinePreviewTestsBuilder;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups.Timelines;

public sealed class SceneTimelinePreviewTests : IDisposable
{
    private static readonly TimelineChoice Door = new("Door", "Door", "");

    private readonly SceneTimelinePreviewTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void PosesThePlayerAsTheTimelineHasItAtTheTimeShown()
    {
        TimelineShot shot = _builder.Show(0.5f)!;

        ShotFigure slider = shot.Figures.Should().ContainSingle().Subject;
        Vector3 bone = BoneOf(slider);
        Vector3.Distance(bone, new Vector3(0.5f, 1, 0)).Should().BeLessThan(0.05f);
    }

    [Fact]
    public void PosesThePlayerAgainWhenTheTimeGoesBack()
    {
        _builder.Show(0.8f);

        TimelineShot shot = _builder.Show(0.25f)!;

        Vector3 bone = BoneOf(shot.Figures[0]);
        Vector3.Distance(bone, new Vector3(0.25f, 1, 0)).Should().BeLessThan(0.05f);
    }

    [Fact]
    public void StandsThePlayerExactlyWhereTheGameWould()
    {
        TimelineShot shot = _builder.ShowUse(UseDoor, Door, 0)!;

        Stance stance = _builder.FindStance(UseDoor, Door);
        ShotFigure reacher = FigureOf(shot, "Reacher");
        Vector3.Distance(reacher.Pose.Joints[0], stance.Position).Should().BeLessThan(1e-3f);
        Vector3.Distance(reacher.Forward, Forward(stance.Rotation)).Should().BeLessThan(1e-3f);
        stance.Position.Z.Should().BeLessThan(0, "it stands before the door, on its own side");
    }

    [Fact]
    public void LeavesThePlayerWhereItStandsWithoutAStance()
    {
        TimelineShot shot = _builder.ShowUse(UseFree, Door, 0)!;

        ShotFigure reacher = FigureOf(shot, "Reacher");
        Vector3.Distance(reacher.Pose.Joints[0], new Vector3(10, 0, -3)).Should().BeLessThan(1e-4f);
        shot.Marks.Should().NotContain(static mark => mark.Kind == ShotMarkKind.Stand);
    }

    [Fact]
    public void OffersOnlyWhatABindingAccepts()
    {
        IReadOnlyList<TimelineBinding> door = _builder.Reacher.Timelines[UseDoor].Bindings;
        IReadOnlyList<TimelineBinding> any = _builder.Reacher.Timelines[UseAny].Bindings;
        IReadOnlyList<TimelineBinding> keeper = _builder.Reacher.Timelines[UseKeeper].Bindings;

        Labels(_builder.Preview.FindChoices(Reaching, door[1])).Should().Equal("Door");
        Labels(_builder.Preview.FindChoices(Reaching, any[1])).Should().Equal("Bell", "Door", "Key");
        Labels(_builder.Preview.FindChoices(Reaching, door[0])).Should().Equal("Reacher");
        Labels(_builder.Preview.FindChoices(Reaching, keeper[1])).Should().Equal("Slider");
    }

    [Fact]
    public void OffersTheSpawnedPartsOfABuilding()
    {
        _builder.WithInn();
        TimelineBinding button = new() { Name = "Button", Source = TimelineBindingSource.Target, Accepts = new Tag("Interactable.Button") };

        IReadOnlyList<TimelineChoice> doors = _builder.Preview.FindChoices(Reaching, _builder.Reacher.Timelines[UseDoor].Bindings[1]);
        IReadOnlyList<TimelineChoice> buttons = _builder.Preview.FindChoices(Reaching, button);

        doors.Should().Contain(Door);
        doors.Should().Contain(static choice => choice.Entity == "Coaching Inn" && choice.Part.StartsWith("storey.0.door.", StringComparison.Ordinal) && choice.Label == "Coaching Inn · " + choice.Part);
        buttons.Should().Contain(static choice => choice.Entity == "Coaching Inn" && choice.Part == "elevator.1.call.0");
        buttons.Should().NotContain(static choice => choice.Part.Contains("door", StringComparison.Ordinal));
    }

    [Fact]
    public void PlaysOnASpawnedPart()
    {
        _builder.WithInn();
        TimelineChoice innDoor = _builder.Preview.FindChoices(Reaching, _builder.Reacher.Timelines[UseDoor].Bindings[1]).First(static choice => choice.Part.Length > 0);

        TimelineShot shot = _builder.ShowUse(UseDoor, innDoor, 0)!;

        Stance stance = _builder.FindStance(UseDoor, innDoor);
        Vector3.Distance(FigureOf(shot, "Reacher").Pose.Joints[0], stance.Position).Should().BeLessThan(1e-3f);
        Vector3 reach = shot.Marks.Single(static mark => mark.Kind == ShotMarkKind.Reach).Position;
        Vector3 used = _builder.FindUsePoint(innDoor);
        Vector2.Distance(new Vector2(reach.X, reach.Z), new Vector2(used.X, used.Z)).Should().BeLessThan(0.01f);
    }

    [Fact]
    public void FindsANamedEntityAsTheGameDoes()
    {
        TimelineShot shot = _builder.ShowAlone(UseKeeper, 0.5f)!;

        shot.Figures.Should().Contain(static figure => figure.Binding == "Keeper" && figure.Name == "Slider" && !figure.IsGhost);
    }

    [Fact]
    public void MarksTheReachAndTheStandWithItsFacing()
    {
        TimelineShot shot = _builder.ShowUse(UseDoor, Door, 0)!;

        Stance stance = _builder.FindStance(UseDoor, Door);
        ShotMark stand = shot.Marks.Single(static mark => mark.Kind == ShotMarkKind.Stand);
        ShotMark reach = shot.Marks.Single(static mark => mark.Kind == ShotMarkKind.Reach);
        stand.Label.Should().Be("Door · Stand");
        Vector3.Distance(stand.Position, stance.Position).Should().BeLessThan(1e-3f);
        Vector3.Distance(stand.Facing, Forward(stance.Rotation)).Should().BeLessThan(1e-3f);
        reach.Label.Should().Be("Door · Reach");
        Vector3.Distance(reach.Position, stance.Reach).Should().BeLessThan(1e-3f);
        Vector3.Distance(reach.Facing, Vector3.UnitZ).Should().BeLessThan(1e-3f, "it is reached into the door's face");
        shot.Sweep.Should().NotBeNull();
        Vector3.Distance(shot.Sweep!.Pivot, new Vector3(10, 0, 0)).Should().BeLessThan(1e-4f);
        shot.Sweep.Radius.Should().BeApproximately(0.9f, 1e-4f);
        shot.Stands.Should().BeApproximately(Flat(stance.Reach - stance.Position), 1e-3f);
    }

    [Fact]
    public void DrawsATargetThatIsNoCharacterAsABoxWithItsBindingsIcon()
    {
        TimelineShot shot = _builder.ShowUse(UseAny, TimelineChoice.Of("Key"), 0)!;

        shot.Boxes.Should().ContainSingle().Which.Should().Match<ShotBox>(static box => box.Binding == "Thing" && box.Name == "Key" && box.Icon == "Target");
    }

    [Fact]
    public void FillsTheReachMarkForAMomentAsTheUseEventPasses()
    {
        _builder.ShowUse(UseDoor, Door, 0.4f)!.Used.Should().BeFalse();
        _builder.ShowUse(UseDoor, Door, 0.6f)!.Used.Should().BeTrue();
        _builder.ShowUse(UseDoor, Door, 0.9f)!.Used.Should().BeFalse();
    }

    [Fact]
    public void SaysHowFarShortAReachFalls()
    {
        TimelineChoice bell = new("Bell", "Bell", "");

        TimelineShot shot = _builder.ShowUse(UseAny, bell, 0)!;

        Stance stance = _builder.FindStance(UseAny, bell);
        stance.Short.Should().BeGreaterThan(0.3f);
        shot.Short.Should().BeApproximately(stance.Short, 1e-4f);
        _builder.ShowUse(UseDoor, Door, 0)!.Short.Should().Be(0);
    }

    [Fact]
    public void StandsOnTheOtherSideOfATwoSidedTargetWhenAsked()
    {
        TimelineShot near = _builder.ShowUse(UseDoor, Door, 0)!;
        Vector3 nearRoot = FigureOf(near, "Reacher").Pose.Joints[0];

        TimelineShot far = _builder.ShowUse(UseDoor, Door, 0, otherSide: true)!;

        Stance mirrored = _builder.FindStance(UseDoor, Door, new Vector3(10, 0, 3));
        Vector3 farRoot = FigureOf(far, "Reacher").Pose.Joints[0];
        near.HasOtherSide.Should().BeTrue();
        nearRoot.Z.Should().BeLessThan(0);
        farRoot.Z.Should().BeGreaterThan(0);
        Vector3.Distance(farRoot, mirrored.Position).Should().BeLessThan(1e-3f);
    }

    [Fact]
    public void CopiesTheLevelAgainAfterAnEffectRan()
    {
        _builder.Show(0.5f, Marked);
        _builder.Preview.Played!.Facts.GetFact(Opened).Should().Be(1);

        _builder.Show(0.1f, Marked);

        _builder.Preview.Played!.Facts.GetFact(Opened).Should().Be(0);
        BoneOf(_builder.Show(0.1f, Marked)!.Figures[0]).X.Should().BeApproximately(0.1f, 0.05f);
    }

    private static Vector3 BoneOf(ShotFigure figure)
    {
        int index = figure.JointNames.ToList().IndexOf("bone");
        return figure.Pose.Joints[index];
    }

    private static ShotFigure FigureOf(TimelineShot shot, string binding) => shot.Figures.Single(figure => figure.Binding == binding && !figure.IsGhost);

    private static Vector3 Forward(Quaternion rotation) => Vector3.Transform(Vector3.UnitZ, rotation);

    private static float Flat(Vector3 way) => new Vector2(way.X, way.Z).Length();

    private static IEnumerable<string> Labels(IReadOnlyList<TimelineChoice> choices) => choices.Select(static choice => choice.Label);
}
