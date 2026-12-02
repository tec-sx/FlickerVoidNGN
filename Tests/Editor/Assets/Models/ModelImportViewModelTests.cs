using FlickerVoid.Editor.Assets.Models;
using FlickerVoid.Engine.Rendering.Meshes;

namespace FlickerVoid.Editor.Assets.Tests.Models;

public sealed class ModelImportViewModelTests : IDisposable
{
    private readonly ModelImportViewModelTestsBuilder _builder = new();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ImportingModelsOpensThePopupOnThem()
    {
        AssetBrowserViewModel browser = _builder.WithFolder("Characters").Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        string shovel = _builder.WriteOutside("Shovel.glb", static model => model.WithPart("Shovel", 2));

        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "Characters", fox, shovel);

        popup.Title.Should().Be("Import");
        popup.Summary.Should().Be("2 models into Characters");
        popup.ConfirmLabel.Should().Be("Import 2");
        popup.Items.Select(static item => item.FileName).Should().Equal("Fox.glb", "Shovel.glb");
        popup.Selected.Should().BeSameAs(popup.Items[0]);
        browser.Status.Should().Be("Characters: 2 models to import");
    }

    [Fact]
    public void MarksTheTilesOfTheModelsBeingImported()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Notes.txt", "notes").Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());

        ModelImportViewModelTestsBuilder.Import(browser, "", fox);

        browser.Assets.Where(static asset => asset.IsImporting).Select(static asset => asset.Path).Should().Equal("Fox.glb");
    }

    [Fact]
    public void ImportingFilesThatAreNotModelsOpensNoPopup()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string wall = _builder.WriteOutside("Wall.reb", "first");

        browser.Import([wall], "");

        browser.ModelImport.Should().BeNull();
    }

    [Fact]
    public void ShowsWhatTheModelHolds()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside(
            "Fox.glb",
            static model => model.WithJoints(triangles: 3).WithTake("Survey", 3.42f).WithTake("Walk", 0.71f).WithTexture().WithoutNormals());

        ModelImportViewModelTestsBuilder.Import(browser, "", fox);

        ModelImportItemViewModel item = browser.ModelImport!.Selected!;
        item.Caption.Should().Be("3 triangles · 2 joints");
        item.NormalsInFile.Should().Be("None");
        item.JointsText.Should().Be("2, from Hips");
        item.Takes.Select(static take => $"{take.Name} {take.Length}").Should().Equal("Survey 3.42 s", "Walk 0.71 s");
        item.TakesNote.Should().Be("2");
        item.ClipsFolder.Should().Be("Animations/Fox");
        item.MaterialsSummary.Should().Be("Painted, 2 × 1 texture");
        item.LevelsSummary.Should().Be("1 level");
    }

    [Fact]
    public void ShowsNoSkeletonOrTakesForAModelWithout()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string shovel = _builder.WriteOutside("Shovel.glb", static model => model.WithPart("Shovel", 1).WithPart("Shovel_LOD1", 1));

        ModelImportViewModelTestsBuilder.Import(browser, "", shovel);

        ModelImportItemViewModel item = browser.ModelImport!.Selected!;
        item.HasSkeleton.Should().BeFalse();
        item.HasTakes.Should().BeFalse();
        item.Caption.Should().Be("1 triangle");
        item.NormalsInFile.Should().Be("Yes");
        item.LevelsSummary.Should().Be("2 levels");
        item.Levels.Select(static level => $"{level.Name} {level.Detail}").Should().Equal("Level 0 1 triangle", "Level 1 1 triangle");
    }

    [Fact]
    public void ChangingASettingWritesTheModelsImportSettingsAtOnce()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        ModelImportItemViewModel item = popup.Selected!;

        item.NormalsOptions[2].ChooseCommand.Execute(null);
        item.SmoothingAngle = 45;
        item.Scale = 0.01f;

        item.Normals.Should().Be(ModelNormals.Smooth);
        item.IsNormalsChanged.Should().BeTrue();
        ModelImportSettings settings = _builder.ReadSettings("Fox.glb");
        settings.Normals.Should().Be(ModelNormals.Smooth);
        settings.SmoothingAngle.Should().Be(45);
        settings.Scale.Should().Be(0.01f);
    }

    [Fact]
    public void ConfirmingWritesAClipForEachKeptTakeAndLeavesTheOthersOutOfTheRig()
    {
        AssetBrowserViewModel browser = _builder.WithFolder("Characters").Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints().WithTake("Survey", 1).WithTake("Walk", 1).WithTake("Run", 1));
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "Characters", fox);
        popup.Selected!.Takes[2].IsKept = false;

        popup.Confirm();

        _builder.ReadClip("Animations/Fox/Fox_Survey.fvclip").Source.Should().Be("Characters/Fox.glb#Survey");
        _builder.ReadClip("Animations/Fox/Fox_Walk.fvclip").Source.Should().Be("Characters/Fox.glb#Walk");
        _builder.ReadText("Animations/Fox/Fox_Walk.fvclip").Should().Contain("\"../../.schemas/clip.schema.json\"");
        _builder.Exists("Animations/Fox/Fox_Run.fvclip").Should().BeFalse();
        ModelImportSettings settings = _builder.ReadSettings("Characters/Fox.glb");
        settings.SkippedTakes.Should().Equal("Run");
        settings.Clips.Should().Be("Animations/Fox");
        browser.ModelImport.Should().BeNull();
        browser.Status.Should().Be("Imported 1 model into Characters.");
    }

    [Fact]
    public void ConfirmingKeepsTheClipsTheTakesHave()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Animations/Fox/Walk.fvclip", "{\"source\": \"Fox.glb#Walk\"}").Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints().WithTake("Walk", 1));
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);

        popup.Confirm();

        _builder.Exists("Animations/Fox/Fox_Walk.fvclip").Should().BeFalse();
    }

    [Fact]
    public void ConfirmingWithoutAClipsFolderWritesNoClips()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints().WithTake("Walk", 1));
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        popup.Selected!.ClipsFolder = "";

        popup.Confirm();

        _builder.Exists("Animations/Fox/Fox_Walk.fvclip").Should().BeFalse();
        _builder.ReadSettings("Fox.glb").Clips.Should().BeEmpty();
    }

    [Fact]
    public void CancellingTakesTheImportedFilesAndTheirSettingsAway()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        popup.Selected!.Scale = 2;

        popup.Cancel();

        _builder.Exists("Fox.glb").Should().BeFalse();
        _builder.Exists("Fox.glb.fvimport").Should().BeFalse();
        browser.ModelImport.Should().BeNull();
        browser.Assets.Should().BeEmpty();
        browser.Status.Should().BeEmpty();
    }

    [Fact]
    public void CancellingAnImportOverAnEarlierOnePutsTheEarlierFileAndSettingsBack()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel first = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        first.Selected!.Scale = 2;
        first.Confirm();
        byte[] earlier = _builder.ReadBytes("Fox.glb");
        _builder.WriteOutside("Fox.glb", static model => model.WithJoints(triangles: 4));
        ModelImportViewModel second = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        second.Selected!.Scale.Should().Be(2);
        second.Selected.Scale = 3;

        second.Cancel();

        _builder.ReadBytes("Fox.glb").Should().Equal(earlier);
        _builder.ReadSettings("Fox.glb").Scale.Should().Be(2);
        browser.SelectedAsset = browser.Assets[0];
        browser.CanReimport.Should().BeTrue();
    }

    [Fact]
    public void RemovingAModelLeavesItOutOfTheImport()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        string shovel = _builder.WriteOutside("Shovel.glb", static model => model.WithPart("Shovel", 1));
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox, shovel);

        popup.Remove(popup.Items[1]);

        _builder.Exists("Shovel.glb").Should().BeFalse();
        popup.Items.Select(static item => item.FileName).Should().Equal("Fox.glb");
        popup.ConfirmLabel.Should().Be("Import 1");
        popup.Summary.Should().Be("1 model into Content");
    }

    [Fact]
    public void RemovingTheLastModelCancelsTheImport()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);

        popup.Remove(popup.Items[0]);

        _builder.Exists("Fox.glb").Should().BeFalse();
        browser.ModelImport.Should().BeNull();
    }

    [Fact]
    public void ReimportingAModelOpensThePopupWithTheSettingsChosenBefore()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints().WithTake("Walk", 1).WithTake("Run", 1));
        ModelImportViewModel first = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        first.Selected!.NormalsOptions[1].ChooseCommand.Execute(null);
        first.Selected.Takes[1].IsKept = false;
        first.Selected.ClipsFolder = "Clips";
        first.Confirm();
        browser.SelectedAsset = browser.Assets.Single(static asset => asset.Path == "Fox.glb");

        browser.CanReimport.Should().BeTrue();
        browser.Reimport();

        ModelImportViewModel popup = browser.ModelImport!;
        popup.Title.Should().Be("Reimport");
        popup.ConfirmLabel.Should().Be("Reimport");
        popup.Summary.Should().Be("1 model in Content");
        ModelImportItemViewModel item = popup.Selected!;
        item.Normals.Should().Be(ModelNormals.Flat);
        item.NormalsOptions.Select(static option => option.IsChosen).Should().Equal(false, true, false);
        item.Takes.Select(static take => take.IsKept).Should().Equal(true, false);
        item.ClipsFolder.Should().Be("Clips");
        browser.Status.Should().Be("Content: 1 model to reimport");
    }

    [Fact]
    public void ReimportingAModelCopiesItAgainAndCancellingPutsTheEarlierCopyBack()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModelTestsBuilder.Import(browser, "", fox).Confirm();
        byte[] earlier = _builder.ReadBytes("Fox.glb");
        _builder.WriteOutside("Fox.glb", static model => model.WithJoints(triangles: 4));
        browser.SelectedAsset = browser.Assets[0];

        browser.Reimport();
        browser.ModelImport!.Selected!.Caption.Should().Be("4 triangles · 2 joints");
        browser.ModelImport.Cancel();

        _builder.ReadBytes("Fox.glb").Should().Equal(earlier);
    }

    [Fact]
    public void ConfirmingAReimportKeepsTheNewCopy()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModelTestsBuilder.Import(browser, "", fox).Confirm();
        _builder.WriteOutside("Fox.glb", static model => model.WithJoints(triangles: 4));
        byte[] newer = File.ReadAllBytes(fox);
        browser.SelectedAsset = browser.Assets[0];

        browser.Reimport();
        browser.ModelImport!.Confirm();

        _builder.ReadBytes("Fox.glb").Should().Equal(newer);
        browser.Status.Should().Be("Reimported Fox.glb.");
    }

    [Fact]
    public void AModelThatWasNotImportedCanBeReimportedToChangeItsSettings()
    {
        AssetBrowserViewModel browser = _builder.WithModel("Fox.glb", static model => model.WithJoints()).Build();
        browser.SelectedAsset = browser.Assets[0];

        browser.CanReimport.Should().BeTrue();
        browser.Reimport();
        browser.ModelImport!.Selected!.Scale = 0.5f;
        browser.ModelImport.Confirm();

        _builder.ReadSettings("Fox.glb").Scale.Should().Be(0.5f);
        _builder.Exists("Fox.glb").Should().BeTrue();
    }

    [Fact]
    public void ReimportingAModelWhoseSourceIsGoneStillOpensItsSettings()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModelTestsBuilder.Import(browser, "", fox).Confirm();
        File.Delete(fox);
        browser.SelectedAsset = browser.Assets[0];

        browser.Reimport();

        browser.ModelImport.Should().NotBeNull();
        browser.Status.Should().Contain(fox);
    }

    [Fact]
    public void OffersTheContentsSkeletonsWithHowManyOfTheirJointsTheModelHas()
    {
        AssetBrowserViewModel browser = _builder.WithSkeleton("Engine/Animation/Humanoid.fvskeleton", "Hips", "Neck", "Head").Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints(jointNamespace: "mixamorig:"));
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        ModelImportItemViewModel item = popup.Selected!;

        item.Skeletons.Select(static choice => $"{choice.Name} {choice.Count}").Should().Equal("Own rig 2 joints", "Humanoid 1 of 3");
        item.Skeleton.Should().BeSameAs(item.Skeletons[0]);
        item.Skeleton = item.Skeletons[1];

        _builder.ReadSettings("Fox.glb").Skeleton.Should().Be("Engine/Animation/Humanoid.fvskeleton");
    }

    [Fact]
    public void ChoosingAModelsTileWhileImportingShowsItsSettings()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        string shovel = _builder.WriteOutside("Shovel.glb", static model => model.WithPart("Shovel", 1));
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox, shovel);

        browser.SelectedAsset = browser.Assets.Single(static asset => asset.Path == "Shovel.glb");
        popup.Selected.Should().BeSameAs(popup.Items[1]);
        popup.Selected = popup.Items[0];

        browser.SelectedAsset!.Path.Should().Be("Fox.glb");
    }
}
