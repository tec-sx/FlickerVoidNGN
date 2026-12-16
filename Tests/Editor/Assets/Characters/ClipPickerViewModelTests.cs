using Straylight.Editor.Assets.Characters;

namespace Straylight.Editor.Assets.Tests.Characters;

public sealed class ClipPickerViewModelTests : IDisposable
{
    private const string Hero = "Characters/Hero.slcharacter";

    private readonly CharacterDocumentTestsBuilder _builder = new();

    [Fact]
    public void TheClipsAndBlendSpacesListWithAPillPerFolder()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().WithHeroClips().OpenTool(Hero);
        ClipPickerViewModel picker = tool.ClipPicker;

        picker.Pills.Select(static pill => (pill.Name, pill.Count)).Should().Equal(("All", 4), ("Actions", 1));
        picker.Rows.Select(static row => row.Name).Should().Equal("Jump", "Move", "Run", "Walk");
        picker.Rows.Single(static row => row.Name == "Move").Detail.Should().Be("0 clips");
        picker.Rows.Single(static row => row.Name == "Walk").IsLoop.Should().BeTrue();
        picker.Rows.Single(static row => row.Name == "Jump").IsLoop.Should().BeFalse();
    }

    [Fact]
    public void AFolderAndASearchNarrowTheClips()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().WithHeroClips().OpenTool(Hero);
        ClipPickerViewModel picker = tool.ClipPicker;

        picker.Search = "u";
        picker.Rows.Select(static row => row.Name).Should().Equal("Jump", "Run");

        picker.Pill = picker.Pills[1];
        picker.Rows.Select(static row => row.Path).Should().Equal("Animations/Hero/Actions/Jump.slclip");

        picker.Reset();
        picker.Rows.Should().HaveCount(4);
    }

    [Fact]
    public void ThePickedBlendSpaceGivesTheLookItsPosesAndTheExplorerShowsWhatEachHolds()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().WithHeroClips().OpenTool(Hero);
        ClipPickerRow move = tool.ClipPicker.Rows.Single(static row => row.Name == "Move");

        tool.Ik.Poses = move.Path;

        CharacterToolViewModel reopened = _builder.OpenTool(Hero);
        reopened.Ik.Poses.Should().Be(move.Path);
        reopened.Ik.PosesName.Should().Be("Move");
        reopened.Explorer.Items.Single(static item => item.Name == "Move").Detail.Should().Be("0 clips");
    }

    [Fact]
    public void TheClipUnderThePointerPlaysWhilePreviewIsOnThenTheChosenOneAgain()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().WithHeroClips().OpenTool(Hero);
        tool.Explorer.Selected = tool.Explorer.Items.Single(static item => item.Name == "Walk");
        ClipPickerViewModel picker = tool.ClipPicker;

        picker.Hovered = picker.Rows.Single(static row => row.Name == "Run");
        tool.PlayingTake.Should().Be("Characters/Hero.glb#Run");

        picker.Hovered = null;
        tool.PlayingTake.Should().Be("Characters/Hero.glb#Walk");

        picker.Preview = false;
        picker.Hovered = picker.Rows.Single(static row => row.Name == "Jump");
        tool.PlayingTake.Should().Be("Characters/Hero.glb#Walk");
    }

    public void Dispose() => _builder.Dispose();
}
