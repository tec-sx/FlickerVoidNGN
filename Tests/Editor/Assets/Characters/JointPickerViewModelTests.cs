using FlickerVoid.Editor.Assets.Characters;

namespace FlickerVoid.Editor.Assets.Tests.Characters;

public sealed class JointPickerViewModelTests : IDisposable
{
    private const string Hero = "Characters/Hero.fvcharacter";

    private readonly CharacterDocumentTestsBuilder _builder = new();

    [Fact]
    public void ThePillsAreAllAndTheSkeletonsMasksWithTheirJointCounts()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        JointPickerViewModel picker = tool.JointPicker;

        picker.Pills.Select(static pill => pill.Name).Should().StartWith(["All", "Spine", "Arms", "Legs"]);
        picker.Pills[0].Count.Should().Be(tool.JointNames.Count);
        picker.Pills[1].Count.Should().Be(5);
        picker.Joints.Should().HaveCount(tool.JointNames.Count);
    }

    [Fact]
    public void AMaskAndASearchNarrowTheJoints()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        JointPickerViewModel picker = tool.JointPicker;

        picker.Pill = picker.Pills.Single(static pill => pill.Name == "Legs");
        picker.Search = "foot";

        picker.Joints.Should().Equal("foot_l", "foot_r");

        picker.Reset();

        picker.Search.Should().BeEmpty();
        picker.Pill.Should().Be(picker.Pills[0]);
    }

    [Fact]
    public void EachJointShowsItsParentAndTheJointsAlreadyInAreMarked()
    {
        JointPickerViewModel picker = _builder.WithHumanoidAndHero().OpenTool(Hero).JointPicker;

        picker.Mark(["spine_04"], JointPickerViewModel.ChainMark);
        picker.Search = "spine";

        picker.Rows.Select(static row => row.Name).Should().Equal("spine_01", "spine_02", "spine_03", "spine_04", "spine_05");
        picker.Rows[0].Note.Should().Be("pelvis");
        picker.Rows[3].IsMarked.Should().BeTrue();
        picker.Rows[3].Note.Should().Be("in the chain");
        picker.Rows[2].IsMarked.Should().BeFalse();

        picker.ClearMarks();

        picker.Rows[3].IsMarked.Should().BeFalse();
        picker.Rows[3].Note.Should().Be("spine_03");
    }

    public void Dispose() => _builder.Dispose();
}
