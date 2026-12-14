using FlickerVoid.EditorLegacy.Assets.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Characters;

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

    [Fact]
    public void AChainsEndIsChosenFromItsRootAndTheJointsBelowIt()
    {
        JointPickerViewModel picker = _builder.WithHumanoidAndHero().OpenTool(Hero).JointPicker;

        picker.Open(JointSelection.Chain, ["upperarm_l", "hand_l"]);
        bool endFirst = picker.IsChoosingEnd;
        int all = picker.Joints.Count;
        picker.ChainRoot = "lowerarm_l";

        endFirst.Should().BeFalse("a chain is chosen from its root");
        picker.IsChain.Should().BeTrue();
        picker.IsChoosingEnd.Should().BeTrue();
        picker.Joints.Should().StartWith("lowerarm_l").And.Contain(["hand_l", "index_03_l"]).And.NotContain(["upperarm_l", "spine_01"]);

        picker.ChooseRootStepCommand.Execute(null);

        picker.IsChoosingEnd.Should().BeFalse();
        picker.Joints.Should().HaveCount(all);

        picker.ChooseEndStepCommand.Execute(null);

        picker.ChainRoot.Should().Be("upperarm_l", "the End step goes on from the chain's own root");
    }

    [Fact]
    public void AChainIsEveryJointFromItsRootDownToItsEnd()
    {
        JointPickerViewModel picker = _builder.WithHumanoidAndHero().OpenTool(Hero).JointPicker;

        picker.FindChain("upperarm_l", "hand_l").Should().Equal("upperarm_l", "lowerarm_l", "hand_l");
        picker.FindChain("hand_l", "hand_l").Should().Equal("hand_l");
        picker.FindChain("hand_l", "upperarm_l").Should().BeEmpty("an end above its root makes no chain");
        picker.FindChain("hand_l", "hand_r").Should().BeEmpty();
    }

    [Fact]
    public void AnOpenChainMarksItsJointsAndAnOpenListItsChosenOnes()
    {
        JointPickerViewModel picker = _builder.WithHumanoidAndHero().OpenTool(Hero).JointPicker;
        picker.Search = "arm_l";

        picker.Open(JointSelection.Chain, ["upperarm_l", "hand_l"]);
        JointPickerRow chained = picker.Rows.Single(static row => row.Name == "lowerarm_l");
        picker.Open(JointSelection.Several, ["upperarm_l"]);
        JointPickerRow notChosen = picker.Rows.Single(static row => row.Name == "lowerarm_l");
        JointPickerRow chosen = picker.Rows.Single(static row => row.Name == "upperarm_l");

        chained.IsMarked.Should().BeTrue("the joints between a chain's root and end are in it");
        chained.Note.Should().Be(JointPickerViewModel.ChainMark);
        picker.IsChain.Should().BeFalse();
        notChosen.IsMarked.Should().BeFalse();
        chosen.Note.Should().Be(JointPickerViewModel.ChosenMark);
    }

    public void Dispose() => _builder.Dispose();
}
