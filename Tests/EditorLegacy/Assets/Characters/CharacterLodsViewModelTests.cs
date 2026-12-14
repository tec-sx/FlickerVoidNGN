using System.Text.Json.Nodes;

using FlickerVoid.EditorLegacy.Assets.Characters;
using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Characters;

public sealed class CharacterLodsViewModelTests : IDisposable
{
    private const string Hero = "Characters/Hero.fvcharacter";

    private readonly CharacterDocumentTestsBuilder _builder = new();

    [Fact]
    public void LevelsStartWithTheWholeCharacterAndEachAddedOneSwitchesSmallerWithFewerWeights()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        int joints = tool.JointNames.Count;

        tool.Lods.AddLevelCommand.Execute(null);
        tool.Lods.AddLevelCommand.Execute(null);

        tool.Lods.Rows.Select(static row => row.Name).Should().Equal("LOD 0", "LOD 1", "LOD 2");
        tool.Lods.Rows[0].Joints.Should().Be(joints);
        tool.Lods.Rows[0].Weights.Should().Be(8);
        tool.Lods.Rows[0].Screen.Should().Be("100 %");
        tool.Lods.Rows[1].Screen.Should().Be("35 %");
        tool.Lods.Rows[1].Weights.Should().Be(4);
        tool.Lods.Rows[2].Screen.Should().Be("12 %");
        tool.Lods.Rows[2].Weights.Should().Be(2);
        tool.Lods.Selected!.Name.Should().Be("LOD 2");
    }

    [Fact]
    public void ALevelDropsMasksKeepsJointsAndSwitchesWhereItIsSet()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        int joints = tool.JointNames.Count;
        tool.Lods.AddLevelCommand.Execute(null);

        tool.Lods.DropMask("Twist");
        tool.Lods.DropMask("Fingers");
        int dropped = tool.Lods.Rows[1].Joints;
        tool.Lods.Keep = ["index_metacarpal_l"];
        tool.Lods.SwitchBelowPercent = 30;
        tool.Lods.ChooseMaxWeightsCommand.Execute(2);

        CharacterToolViewModel reopened = _builder.OpenTool(Hero);
        CharacterLod lod = reopened.Document.File.Lods.Single();
        lod.Drop.Should().Equal("Twist", "Fingers");
        lod.Keep.Should().Equal("index_metacarpal_l");
        lod.SwitchBelow.Should().BeApproximately(0.3f, 1e-5f);
        lod.MaxWeights.Should().Be(2);
        dropped.Should().BeLessThan(joints - 16);
        reopened.Lods.Rows[1].Joints.Should().Be(dropped + 1);
    }

    [Fact]
    public void TheListsShowEachChangeAndAChangeToWhatIsThereAlreadyIsNoUndoStep()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        tool.Lods.AddLevelCommand.Execute(null);
        List<string> told = [];
        tool.Lods.PropertyChanged += (_, e) => told.Add(e.PropertyName!);

        tool.Lods.DropMask("Twist");
        tool.Lods.DropMask("Twist");
        tool.Lods.SwitchBelowPercent = tool.Lods.SwitchBelowPercent;
        _builder.Content.GetHistory(Hero).Undo();
        tool.Document.Reload();

        told.Should().Contain(nameof(CharacterLodsViewModel.Drop));
        tool.Document.File.Lods.Single().Drop.Should().BeEmpty("the drop was the last step");
    }

    [Fact]
    public void ASkinsSharesAreWrittenToItsModelsImportSettingsForTheBuilderToSimplify()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        tool.Lods.AddLevelCommand.Execute(null);
        tool.Lods.AddLevelCommand.Execute(null);

        tool.Lods.Meshes.Single(static row => row.Part == "Body").KeepPercent = 25;

        JsonObject settings = _builder.ReadHeld("Characters/Body.glb.fvimport");
        settings["lods"]!.AsArray().Select(static share => share!.GetValue<float>()).Should().Equal(0.5f, 0.25f);
        _builder.ReadHeld("Characters/Coat.glb.fvimport")["lods"]!.AsArray().Should().HaveCount(2);
    }

    [Fact]
    public void EachPartsMeshIsSimplifiedByAShareOrTakenFromAFile()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        tool.Lods.AddLevelCommand.Execute(null);

        CharacterLodMeshRow body = tool.Lods.Meshes.Single(static row => row.Part == "Body");
        body.IsAuto.Should().BeTrue();
        body.KeepPercent = 33;
        CharacterLodMeshRow coat = tool.Lods.Meshes.Single(static row => row.Part == "Coat");
        coat.File = "Characters/Coat_1.glb";

        CharacterLod lod = _builder.OpenTool(Hero).Document.File.Lods.Single();
        lod.Meshes["Body"].Keep.Should().BeApproximately(0.33f, 1e-5f);
        lod.Meshes["Coat"].File.Should().Be("Characters/Coat_1.glb");
    }

    public void Dispose() => _builder.Dispose();
}
