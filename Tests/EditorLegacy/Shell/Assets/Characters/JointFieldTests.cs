using FlickerVoid.EditorLegacy.Assets.Characters;

namespace FlickerVoid.EditorLegacy.Tests.Assets.Characters;

public sealed class JointFieldTests
{
    private readonly JointFieldTestsBuilder _builder = new();

    [Fact]
    public async Task AChainShowsItsRootOverItsEndAndHowManyJointsItHolds()
    {
        _builder.Selection = JointSelection.Chain;
        _builder.Joints = ["upperarm", "hand"];

        await _builder.Run(() =>
        {
            JointField field = _builder.Field;
            field.IsChain.Should().BeTrue();
            field.Shown.Should().Be("upperarm");
            field.EndShown.Should().Be("hand");
            field.ShowsNote.Should().BeFalse("a chain tells its count beside its end");
            field.Note.Should().Be("3 joints");
            field.Icon.Should().BeSameAs(LucideIcons.Link);
        });
    }

    [Fact]
    public async Task AChainPickedInTheViewportTakesItsRootThenItsEndEitherWayRound()
    {
        _builder.Selection = JointSelection.Chain;

        await _builder.Run(() =>
        {
            JointField field = _builder.Field;
            field.Pick("upperarm");
            bool waiting = field.IsPicking;
            IReadOnlyList<string>? before = field.Joints;
            field.Pick("hand");
            IReadOnlyList<string>? downward = field.Joints;
            field.Pick("hand");
            field.Pick("clavicle");

            waiting.Should().BeTrue("a chain's first pick is its root, and the pick waits on for its end");
            before.Should().BeNull();
            downward.Should().Equal("upperarm", "lowerarm", "hand");
            field.Joints.Should().Equal("clavicle", "upperarm", "lowerarm", "hand");
            field.IsPicking.Should().BeFalse();
        });
    }

    [Fact]
    public async Task AChainIgnoresAnEndOffItsLineAndAGivenUpPickStartsAgain()
    {
        _builder.Selection = JointSelection.Chain;
        _builder.Joints = ["upperarm", "hand"];

        await _builder.Run(() =>
        {
            JointField field = _builder.Field;
            field.Pick("lowerarm");
            field.Pick("twist");
            IReadOnlyList<string>? offLine = field.Joints;
            field.Pick("lowerarm");
            field.Pick(null);
            field.Pick("clavicle");
            field.Pick("upperarm");

            offLine.Should().Equal("upperarm", "hand");
            field.Joints.Should().Equal("clavicle", "upperarm");
        });
    }

    [Fact]
    public async Task SeveralJointsAreToggledInAndOut()
    {
        _builder.Selection = JointSelection.Several;

        await _builder.Run(() =>
        {
            JointField field = _builder.Field;
            string empty = field.Shown;
            field.Pick("hand");
            field.Pick("twist");
            field.Pick("hand");

            empty.Should().Be("None");
            field.Joints.Should().Equal("twist");
            field.Shown.Should().Be("twist");
            field.Icon.Should().BeSameAs(LucideIcons.List);
        });
    }

    [Fact]
    public async Task OneJointIsReplacedByTheNextPicked()
    {
        await _builder.Run(() =>
        {
            JointField field = _builder.Field;
            field.Pick("hand");
            field.Pick("twist");

            field.Joint.Should().Be("twist");
            field.Note.Should().BeEmpty();
            field.Icon.Should().BeSameAs(LucideIcons.Bone);
        });
    }
}
