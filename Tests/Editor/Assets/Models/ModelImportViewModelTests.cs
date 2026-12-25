using Straylight.Editor.Assets.Buildings.Rows;
using Straylight.Editor.Assets.Models;
using Straylight.Tools.Builder.Formats;

namespace Straylight.Editor.Assets.Tests.Models;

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
        popup.Status.Should().Be("Characters: 2 models to import");
        browser.Status.Should().BeEmpty();
    }

    [Fact]
    public void ShowsTheModelBuildingUntilItIsBuilt()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        ModelImportItemViewModel item = popup.Items[0];
        string waiting = item.BuildNote;

        _builder.WriteBuildStatus(new ContentBuildStatus("Fox.glb", 0, 2, []));
        string building = item.BuildNote;
        _builder.WriteBuilt("Fox.glb");
        _builder.WriteBuildStatus(ContentBuildStatus.Idle);

        waiting.Should().Be("Not built yet");
        building.Should().Be("Building · 1 of 2");
        item.BuildNote.Should().BeEmpty();
        item.Problem.Should().BeEmpty();
    }

    [Fact]
    public void ShowsWhyTheModelFailedToBuild()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);

        _builder.WriteBuildStatus(new ContentBuildStatus(null, 0, 0, [new ContentBuildProblem("Fox.glb", "Out of memory.")]));

        popup.Items[0].Problem.Should().Be("Fox.glb failed to build: Out of memory.");
        popup.Items[0].BuildNote.Should().BeEmpty();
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
        item.IsSmoothingAngleChanged.Should().BeTrue();
        item.IsScaleChanged.Should().BeTrue();
        ModelImportSettings settings = _builder.ReadSettings("Fox.glb");
        settings.Normals.Should().Be(ModelNormals.Smooth);
        settings.SmoothingAngle.Should().Be(45);
        settings.Scale.Should().Be(0.01f);
    }

    [Fact]
    public void ChoosingTheChosenNormalsAgainTellsTheirToggleTheyAreStillChosen()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        ChoiceOption chosen = popup.Selected!.NormalsOptions[0];
        List<string?> told = [];
        chosen.PropertyChanged += (_, args) => told.Add(args.PropertyName);

        chosen.ChooseCommand.Execute(null);

        chosen.IsChosen.Should().BeTrue();
        told.Should().Contain(nameof(ChoiceOption.IsChosen));
    }

    [Fact]
    public void ResettingTheMeshPutsTheFilesNormalsAndSizeBack()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        ModelImportItemViewModel item = popup.Selected!;
        item.NormalsOptions[2].ChooseCommand.Execute(null);
        item.SmoothingAngle = 45;
        item.Scale = 0.01f;

        item.ResetMeshCommand.Execute(null);

        item.Normals.Should().Be(ModelNormals.Import);
        item.IsNormalsChanged.Should().BeFalse();
        item.IsSmoothingAngleChanged.Should().BeFalse();
        item.IsScaleChanged.Should().BeFalse();
        item.NormalsOptions.Select(static option => option.IsChosen).Should().Equal(true, false, false);
        ModelImportSettings settings = _builder.ReadSettings("Fox.glb");
        settings.SmoothingAngle.Should().Be(60);
        settings.Scale.Should().Be(1);
    }

    [Fact]
    public void ChoosesTheModelsOwnRigAgain()
    {
        AssetBrowserViewModel browser = _builder.WithSkeleton("Engine/Animation/Humanoid.slskeleton", "Hips", "Spine").Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        ModelImportItemViewModel item = popup.Selected!;
        item.Skeleton = item.Skeletons[1];
        item.IsSkeletonChanged.Should().BeTrue();

        item.UseOwnRigCommand.Execute(null);

        item.Skeleton.Should().BeSameAs(item.Skeletons[0]);
        item.IsSkeletonChanged.Should().BeFalse();
        _builder.ReadSettings("Fox.glb").Skeleton.Should().BeEmpty();
    }

    [Fact]
    public void KeepsOrLeavesOutEveryTakeAtOnce()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints().WithTake("Survey", 1).WithTake("Walk", 1));
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        ModelImportItemViewModel item = popup.Selected!;

        item.LeaveAllTakesOutCommand.Execute(null);

        item.Takes.Select(static take => take.IsKept).Should().Equal(false, false);
        _builder.ReadSettings("Fox.glb").SkippedTakes.Should().Equal("Survey", "Walk");

        item.KeepAllTakesCommand.Execute(null);

        item.Takes.Select(static take => take.IsKept).Should().Equal(true, true);
        _builder.ReadSettings("Fox.glb").SkippedTakes.Should().BeEmpty();
    }

    [Fact]
    public void OffersTheContentsFoldersForTheClips()
    {
        AssetBrowserViewModel browser = _builder.WithFolder("Characters").WithFolder("Animations/Fox").Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints().WithTake("Walk", 1));

        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "Characters", fox);

        popup.Selected!.Folders.Should().Contain(["Characters", "Animations", "Animations/Fox"]);
    }

    [Fact]
    public void FilesCanNotBeMovedRenamedOrDeletedWhileModelsAreImporting()
    {
        AssetBrowserViewModel browser = _builder.WithFolder("Characters").WithFile("Notes.txt", "notes").Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        AssetEntry model = browser.Assets.Single(static asset => asset.Path == "Fox.glb");

        browser.Delete();
        browser.Rename("Wolf.glb");
        browser.MoveTo(model, "Characters");

        _builder.Exists("Fox.glb").Should().BeTrue();
        _builder.Exists("Wolf.glb").Should().BeFalse();
        _builder.Exists("Characters/Fox.glb").Should().BeFalse();
        browser.Status.Should().Be("Import or cancel the models first.");
        popup.Items.Should().ContainSingle();
    }

    [Fact]
    public void ConfirmingWritesAClipForEachKeptTakeAndLeavesTheOthersOutOfTheRig()
    {
        AssetBrowserViewModel browser = _builder.WithFolder("Characters").Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints().WithTake("Survey", 1).WithTake("Walk", 1).WithTake("Run", 1));
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "Characters", fox);
        popup.Selected!.Takes[2].IsKept = false;

        popup.Confirm();

        _builder.ReadClip("Animations/Fox/Fox_Survey.slclip").Source.Should().Be("Characters/Fox.glb#Survey");
        _builder.ReadClip("Animations/Fox/Fox_Walk.slclip").Source.Should().Be("Characters/Fox.glb#Walk");
        _builder.Exists("Animations/Fox/Fox_Run.slclip").Should().BeFalse();
        ModelImportSettings settings = _builder.ReadSettings("Characters/Fox.glb");
        settings.SkippedTakes.Should().Equal("Run");
        settings.Clips.Should().Be("Animations/Fox");
        browser.ModelImport.Should().BeNull();
        browser.Status.Should().Be("Imported 1 model into Characters.");
    }

    [Fact]
    public void ConfirmingKeepsTheClipsTheTakesHave()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Animations/Fox/Walk.slclip", "{\"source\": \"Fox.glb#Walk\"}").Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints().WithTake("Walk", 1));
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);

        popup.Confirm();

        _builder.Exists("Animations/Fox/Fox_Walk.slclip").Should().BeFalse();
    }

    [Fact]
    public void ConfirmingWithoutAClipsFolderWritesNoClips()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints().WithTake("Walk", 1));
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        popup.Selected!.ClipsFolder = "";

        popup.Confirm();

        _builder.Exists("Animations/Fox/Fox_Walk.slclip").Should().BeFalse();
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
        _builder.Exists("Fox.glb.slimport").Should().BeFalse();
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
        popup.Status.Should().Be("Content: 1 model to reimport");
        browser.Status.Should().BeEmpty();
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
    public void CancellingAReimportOfAModelGoneFromTheContentKeepsWhereItWasImportedFrom()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModelTestsBuilder.Import(browser, "", fox).Confirm();
        browser.SelectedAsset = browser.Assets[0];
        _builder.Delete("Fox.glb");

        browser.Reimport();
        browser.ModelImport!.Cancel();

        _builder.Exists("Fox.glb").Should().BeFalse();
        _builder.ReadText(ImportSources.FileName).Should().Contain("Fox.glb");
    }

    [Fact]
    public void ManyTakesAreSearchedByName()
    {
        AssetBrowserViewModel browser = _builder.Build();
        string pack = _builder.WriteOutside("Pack.glb", static model =>
        {
            model.WithJoints();
            for (int take = 0; take < 14; take++)
            {
                model.WithTake($"Walk {take}", 1);
            }

            model.WithTake("Run", 1);
        });
        ModelImportItemViewModel item = ModelImportViewModelTestsBuilder.Import(browser, "", pack).Selected!;

        item.TakesSearch = "run";

        item.HasManyTakes.Should().BeTrue();
        item.ShownTakes.Select(static take => take.Name).Should().Equal("Run");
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
    public void ChangingASettingKeepsTheCommentsOfTheModelsSettingsFile()
    {
        const string text = "{\n  // Made in centimetres.\n  \"scale\": 0.010,\n  \"normals\": \"smooth\"\n}\n";
        AssetBrowserViewModel browser = _builder.WithModel("Fox.glb", static model => model.WithJoints()).WithFile("Fox.glb.slimport", text).Build();
        browser.SelectedAsset = browser.Assets.Single(static asset => asset.Path == "Fox.glb");
        browser.Reimport();

        browser.ModelImport!.Selected!.Scale = 0.02f;

        _builder.ReadText("Fox.glb.slimport").Should().Be(text.Replace("0.010", "0.02"));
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
        AssetBrowserViewModel browser = _builder.WithSkeleton("Engine/Animation/Humanoid.slskeleton", "Hips", "Neck", "Head").Build();
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints(jointNamespace: "mixamorig:"));
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        ModelImportItemViewModel item = popup.Selected!;

        item.Skeletons.Select(static choice => $"{choice.Name} {choice.Count}").Should().Equal("Own rig 2 joints", "Humanoid 1 of 3");
        item.Skeleton.Should().BeSameAs(item.Skeletons[0]);
        item.Skeleton = item.Skeletons[1];

        _builder.ReadSettings("Fox.glb").Skeleton.Should().Be("Engine/Animation/Humanoid.slskeleton");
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

    [Fact]
    public void DrawsTheChosenModelPosedByItsTakeAsTheTakePlays()
    {
        AssetBrowserViewModel browser = _builder.Build();
        IModelPreview preview = _builder.WithPreview(browser);
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints().WithTake("Survey", 1).WithTake("Walk", 1));
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        ModelImportItemViewModel item = popup.Selected!;
        item.PreviewTake = item.Takes[1];

        popup.Tick(0.1f, 40, 20);
        item.IsPlaying = false;
        item.ShowsSkeleton = false;
        popup.Tick(0.1f, 40, 20);

        preview.Received(1).Render(Arg.Is<ModelPreviewView>(static view => view.Model == "Fox.glb" && view.Take == "Walk" && view.ShowsSkeleton && view.ShowsMesh), 0.1f, 40, 20);
        preview.Received(1).Render(Arg.Is<ModelPreviewView>(static view => !view.ShowsSkeleton), 0, 40, 20);
        popup.PreviewPixels.Should().Equal(ModelImportViewModelTestsBuilder.PreviewPixels);
    }

    [Fact]
    public void DrawsAStillPreviewAgainOnlyTwiceASecond()
    {
        AssetBrowserViewModel browser = _builder.Build();
        IModelPreview preview = _builder.WithPreview(browser);
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        popup.Selected!.IsPlaying = false;
        popup.Selected.Turns = false;

        popup.Tick(0.1f, 40, 20);
        popup.Tick(0.1f, 40, 20);
        popup.Tick(0.1f, 40, 20);
        int still = preview.ReceivedCalls().Count();
        popup.Tick(0.4f, 40, 20);

        still.Should().Be(1);
        preview.ReceivedCalls().Should().HaveCount(2);
    }

    [Fact]
    public void ClearsThePreviewOfAModelWithAProblem()
    {
        AssetBrowserViewModel browser = _builder.Build();
        _builder.WithPreview(browser);
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);
        popup.Tick(0.1f, 40, 20);

        ContentBuildProblem failure = new(popup.Selected!.Path, "Can't be read.");
        ContentBuildStatus failed = new(null, 0, 0, [failure]);
        popup.Selected.ShowBuild(failed);
        popup.Tick(0.1f, 40, 20);

        popup.PreviewPixels.Should().BeNull();
    }

    [Fact]
    public void TurnsTheModelWhileTurningAndAsDragged()
    {
        AssetBrowserViewModel browser = _builder.Build();
        IModelPreview preview = _builder.WithPreview(browser);
        List<ModelPreviewView> views = [];
        preview.Render(Arg.Do<ModelPreviewView>(views.Add), Arg.Any<float>(), Arg.Any<int>(), Arg.Any<int>());
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);

        popup.Tick(1, 40, 20);
        popup.Selected!.Turns = true;
        popup.Tick(1, 40, 20);
        popup.Selected.Turns = false;
        popup.Orbit(0.5f, -0.25f);
        popup.Tick(1, 40, 20);

        views[1].Yaw.Should().BeApproximately(views[0].Yaw + ModelImportViewModel.TurnSpeed, 1e-5f);
        views[2].Yaw.Should().BeApproximately(views[1].Yaw + 0.5f, 1e-5f);
        views[2].Pitch.Should().BeApproximately(views[1].Pitch - 0.25f, 1e-5f);
    }

    [Fact]
    public void LetsThePreviewGoAsThePopupCloses()
    {
        AssetBrowserViewModel browser = _builder.Build();
        IModelPreview preview = _builder.WithPreview(browser);
        string fox = _builder.WriteOutside("Fox.glb", static model => model.WithJoints());
        ModelImportViewModel popup = ModelImportViewModelTestsBuilder.Import(browser, "", fox);

        popup.Cancel();

        ((IDisposable)preview).Received(1).Dispose();
    }
}
