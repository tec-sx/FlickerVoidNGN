using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Characters;
using FlickerVoid.Tools.Builder.Formats;
using Straylight.Framework.Gameplay.Animation.Actors;

namespace Straylight.Editor.Assets.Tests.Characters;

public sealed class CharacterToolViewModelTests : IDisposable
{
    private const string Hero = "Characters/Hero.slcharacter";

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
    public void ThePanelIsTitledByItsCategoryOrByThePartShown()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        tool.Category = CharacterCategory.Ik;
        string ik = tool.PanelTitle;
        tool.Category = CharacterCategory.Lods;
        string lods = tool.PanelTitle;

        tool.Parts.AddSocketCommand.Execute(null);

        ik.Should().Be("IK");
        lods.Should().Be("LODs");
        tool.PanelTitle.Should().Be("Socket");
    }

    [Fact]
    public void TheHeaderNamesTheCharacterWhatItExtendsAndItsJoints()
    {
        _builder.WithHumanoidAndHero().WithFile("Characters/Fox.slcharacter", """{ "$format": 1, "parts": { "Body": { "kind": "Skin", "mesh": "Characters/Fox.glb" } } }""")
            .WithRig("Characters/Fox.glb", ["b_Root", "b_Hip", "b_Tail"], [-1, 0, 1]);

        CharacterToolViewModel hero = _builder.OpenTool(Hero);
        CharacterToolViewModel fox = _builder.OpenTool("Characters/Fox.slcharacter");

        hero.Subtitle.Should().Be("extends Humanoid.slcharacter");
        hero.JointCount.Should().Be($"{hero.JointNames.Count} joints");
        fox.Subtitle.Should().Be("Characters/Fox.slcharacter");
        fox.JointCount.Should().Be("3 joints");
    }

    [Fact]
    public void FilesShowWhatTheCharacterExtendsAndResetAChange()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);

        tool.Files.Extends.Should().Be("Characters/Humanoid.slcharacter");
        tool.Files.Skeleton.Should().Be("Extensions/Biped/Humanoid.slskeleton");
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

        tool.Skinning.Method = SkinMethodType.Linear;
        tool.Skinning.ChooseMaxWeightsCommand.Execute(4);

        CharacterToolViewModel reopened = _builder.OpenTool(Hero);
        reopened.Skinning.Method.Should().Be(SkinMethodType.Linear);
        reopened.Skinning.MaxWeights.Should().Be(4);
        reopened.Skinning.WeightChoices.Single(static choice => choice.Weights == 4).IsChosen.Should().BeTrue();
        reopened.Files.Changes.Select(static change => change.Name).Should().Contain(["skinning · method", "skinning · maxWeights"]);
    }

    [Fact]
    public void ARigItCannotReadSaysWhyInsteadOfShowingNoJoints()
    {
        _builder.WithFile("Characters/Fox.slcharacter", """{ "$format": 1, "parts": { "Body": { "kind": "Skin", "mesh": "Characters/Fox.glb" } } }""")
            .WithOldRig("Characters/Fox.glb");

        CharacterToolViewModel tool = _builder.OpenTool("Characters/Fox.slcharacter");

        tool.RigProblem.Should().StartWith("Characters/Fox.slrig: The rig is version").And.Contain("Build the content again");
        tool.HasRigProblem.Should().BeTrue();
    }

    [Fact]
    public void ARigItReadsHasNoProblem()
    {
        _builder.WithFile("Characters/Fox.slcharacter", """{ "$format": 1, "parts": { "Body": { "kind": "Skin", "mesh": "Characters/Fox.glb" } } }""")
            .WithRig("Characters/Fox.glb", ["b_Root"], [-1]);

        CharacterToolViewModel tool = _builder.OpenTool("Characters/Fox.slcharacter");

        tool.RigProblem.Should().BeEmpty();
        tool.HasRigProblem.Should().BeFalse();
    }

    [Fact]
    public void ACharacterNamingNoSkeletonOffersTheJointsOfItsBodysRigOrOfTheSkeletonTheRigNames()
    {
        _builder.WithFile("Characters/Fox.slcharacter", """{ "$format": 1, "parts": { "Body": { "kind": "Skin", "mesh": "Characters/Fox.glb" } } }""")
            .WithRig("Characters/Fox.glb", ["b_Root", "b_Hip", "b_Tail"], [-1, 0, 1]);

        CharacterToolViewModel tool = _builder.OpenTool("Characters/Fox.slcharacter");

        tool.JointNames.Should().Equal("b_Root", "b_Hip", "b_Tail");
        tool.JointPicker.Rows.Select(static row => row.Name).Should().Equal("b_Root", "b_Hip", "b_Tail");
        tool.JointPicker.Rows[2].Note.Should().Be("b_Hip");

        _builder.WithRig("Characters/Fox.glb", ["b_Root"], [-1], "Extensions/Biped/Humanoid.slskeleton");
        CharacterToolViewModel posed = _builder.OpenTool("Characters/Fox.slcharacter");

        posed.JointNames.Should().Contain("pelvis");
    }

    [Fact]
    public void TheExplorerListsTheClipsByFolderAndChoosingOnePlaysItsTake()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().WithHeroClips().OpenTool(Hero);

        tool.Explorer.Items.Select(static item => item.Name).Should().Equal("Actions", "Jump", "Run", "Walk", "Move");
        tool.Explorer.Items[0].IsFolder.Should().BeTrue();
        tool.Explorer.Items[1].Depth.Should().Be(1);

        tool.Explorer.Selected = tool.Explorer.Items.Single(static item => item.Name == "Run");

        tool.PlayingTake.Should().Be("Characters/Hero.glb#Run");
        tool.PlayingClip.Should().Be("Animations/Hero/Run.slclip");
        tool.Clip!.Name.Should().Be("Run");
        tool.Clip.Loop.Should().BeTrue();
    }

    [Fact]
    public void ChoosingABlendSpaceOpensItsViewInPlaceOfTheClipsAndAClipClosesIt()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().WithHeroClips().OpenTool(Hero);
        tool.Explorer.Selected = tool.Explorer.Items.Single(static item => item.Name == "Run");

        tool.Explorer.Selected = tool.Explorer.Items.Single(static item => item.Name == "Move");

        tool.BlendSpace!.Path.Should().Be("Animations/Hero/Move.slblend");
        tool.Clip.Should().BeNull();
        tool.ClipDock.Should().BeNull();
        tool.Explorer.Selected = tool.Explorer.Items.Single(static item => item.Name == "Walk");
        tool.BlendSpace.Should().BeNull();
        tool.Clip!.Name.Should().Be("Walk");
    }

    [Fact]
    public void ChoosingASetupOpensItsMachineInPlaceOfTheBlendSpaceAndAClipClosesIt()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().WithHeroClips()
            .WithFile("Animations/Hero/Hero.slanim", """{ "machines": {} }""").OpenTool(Hero);
        tool.Explorer.Selected = tool.Explorer.Items.Single(static item => item.Name == "Move");
        CharacterExplorerItem setup = tool.Explorer.Items.Single(static item => item.Name == "Hero");

        tool.Explorer.Selected = setup;
        string? opened = tool.SetupPath;
        bool blendSpace = tool.BlendSpace is not null;
        tool.Explorer.Selected = tool.Explorer.Items.Single(static item => item.Name == "Walk");

        setup.Icon.Should().Be(AssetTypes.AnimationSetup.Icon);
        opened.Should().Be("Animations/Hero/Hero.slanim");
        blendSpace.Should().BeFalse();
        tool.SetupPath.Should().BeNull();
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
