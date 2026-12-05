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

    public void Dispose() => _builder.Dispose();
}
