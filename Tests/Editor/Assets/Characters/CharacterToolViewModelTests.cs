using FlickerVoid.Editor.Assets.Characters;
using FlickerVoid.Engine.Rendering.Meshes;

namespace FlickerVoid.Editor.Assets.Tests.Characters;

public sealed class CharacterToolViewModelTests : IDisposable
{
    private const string Hero = "Characters/Hero.fvcharacter";

    private readonly CharacterDocumentTestsBuilder _builder = new();

    [Fact]
    public void TheRailHoldsTheCategoriesInTheMockupsOrderAndOpensOnFiles()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);

        tool.Categories.Should().Equal(
            CharacterCategory.Ik,
            CharacterCategory.Jiggle,
            CharacterCategory.Impulses,
            CharacterCategory.Lods,
            CharacterCategory.Skinning,
            CharacterCategory.Bounds,
            CharacterCategory.Files);
        tool.Category.Should().Be(CharacterCategory.Files);
        tool.Name.Should().Be("Hero");
    }

    [Fact]
    public void FilesShowWhatTheCharacterExtendsAndResetAChange()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);

        tool.Files.Extends.Should().Be("Characters/Humanoid.fvcharacter");
        tool.Files.Skeleton.Should().Be("Engine/Animation/Humanoid.fvskeleton");
        tool.Files.ChangesHeading.Should().Be("Changed from Humanoid");
        CharacterChangeRow coat = tool.Files.Changes.Single();
        coat.Name.Should().Be("parts · Coat");

        coat.ResetCommand.Execute(null);

        tool.Files.Changes.Should().BeEmpty();
        tool.Skinning.Parts.Select(static part => part.Name).Should().Equal("Body");
    }

    [Fact]
    public void SkinningEditsTheMethodAndTheMostWeights()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);

        tool.Skinning.Method = SkinMethod.Linear;
        tool.Skinning.ChooseMaxWeightsCommand.Execute(4);

        CharacterToolViewModel reopened = _builder.OpenTool(Hero);
        reopened.Skinning.Method.Should().Be(SkinMethod.Linear);
        reopened.Skinning.MaxWeights.Should().Be(4);
        reopened.Skinning.WeightChoices.Single(static choice => choice.Weights == 4).IsChosen.Should().BeTrue();
        reopened.Files.Changes.Select(static change => change.Name).Should().Contain(["skinning · method", "skinning · maxWeights"]);
    }

    [Fact]
    public void TheExplorerListsTheClipsByFolderAndChoosingOnePlaysItsTake()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().WithHeroClips().OpenTool(Hero);

        tool.Explorer.Items.Select(static item => item.Name).Should().Equal("Actions", "Jump", "Run", "Walk", "Move");
        tool.Explorer.Items[0].IsFolder.Should().BeTrue();
        tool.Explorer.Items[1].Depth.Should().Be(1);

        tool.Explorer.Selected = tool.Explorer.Items.Single(static item => item.Name == "Run");

        tool.PlayingTake.Should().Be("Run");
        tool.PlayingClip.Should().Be("Animations/Hero/Run.fvclip");
        tool.Clip!.Name.Should().Be("Run");
        tool.Clip.Loop.Should().BeTrue();
    }

    [Fact]
    public void ChoosingABlendSpaceOpensItsViewInPlaceOfTheClipsAndAClipClosesIt()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().WithHeroClips().OpenTool(Hero);
        tool.Explorer.Selected = tool.Explorer.Items.Single(static item => item.Name == "Run");

        tool.Explorer.Selected = tool.Explorer.Items.Single(static item => item.Name == "Move");

        tool.BlendSpace!.Path.Should().Be("Animations/Hero/Move.fvblend");
        tool.Clip.Should().BeNull();
        tool.ClipDock.Should().BeNull();
        tool.Explorer.Selected = tool.Explorer.Items.Single(static item => item.Name == "Walk");
        tool.BlendSpace.Should().BeNull();
        tool.Clip!.Name.Should().Be("Walk");
    }

    [Fact]
    public void TheExplorersFoldersCountTheirClipsAndTheFilterKeepsTheMatchesWithTheirFolders()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().WithHeroClips().OpenTool(Hero);

        tool.Explorer.Items[0].Detail.Should().Be("1");

        tool.Explorer.Filter = "ju";

        tool.Explorer.Items.Select(static item => item.Name).Should().Equal("Actions", "Jump");
    }

    [Fact]
    public void TheExplorersRailShowsTheAnimationsTheSkeletonsJointsAsATreeOrTheParts()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);

        tool.ExplorerSections.Should().Equal(CharacterExplorerSection.Animations, CharacterExplorerSection.Skeleton, CharacterExplorerSection.Parts);
        tool.ExplorerSection.Should().Be(CharacterExplorerSection.Animations);
        tool.IsAnimationsShown.Should().BeTrue();

        tool.ExplorerSection = CharacterExplorerSection.Skeleton;

        tool.IsSkeletonShown.Should().BeTrue();
        tool.Joints[0].Name.Should().Be("root");
        tool.Joints[0].Depth.Should().Be(0);
        CharacterExplorerItem pelvis = tool.Joints.Single(static joint => joint.Name == "pelvis");
        pelvis.Depth.Should().Be(1);
        tool.Joints.Should().HaveCount(tool.JointNames.Count);
    }

    public void Dispose() => _builder.Dispose();
}
