using System.Diagnostics;

using Avalonia.Threading;

using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Music;
using Straylight.Editor.Tests;

namespace Straylight.Editor.Assets.Tests;

public sealed class AssetBrowserViewModelTests : IDisposable
{
    private readonly AssetBrowserViewModelTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ResolvingAChoiceIgnoresTheDrawersPreviousSearchAndType()
    {
        _builder.WithFile("Rooms/Cache.slscene");
        _builder.WithFile("Props/Cache.glb");
        AssetBrowserViewModel browser = _builder.Build();
        browser.SearchText = "missing";
        browser.SelectedFilter = browser.Filters[1];

        AssetEntry? asset = browser.Reveal("Props/Cache.glb");

        asset.Should().NotBeNull();
        browser.SelectedAsset.Should().BeSameAs(asset);
        browser.FolderName.Should().Be("Props");
        browser.SearchText.Should().BeEmpty();
        browser.SelectedFilter.IsAll.Should().BeTrue();
    }

    [Fact]
    public async Task DiskChangesRefreshTheLatestQueryAndDoNotInterruptDrawerActions()
    {
        await HeadlessEditor.Session.Dispatch(CheckIndex, CancellationToken.None);
    }

    private void CheckIndex()
    {
        _builder.WithFile("Art/Original.glb");
        AssetBrowserViewModel browser = _builder.Build();
        browser.StartIndex();
        try
        {
            browser.SearchText = "Original";
            WaitForResult("Art/Original.glb");
            browser.IsInteracting = true;
            _builder.WithFile("Art/Sub/Added.glb");
            Dispatcher.UIThread.RunJobs();
            browser.SelectedAsset = browser.Items[0];
            browser.IsInteracting = false;
            browser.SearchText = "Added";
            WaitForResult("Art/Sub/Added.glb");
            browser.FindFiles("Original").Should().ContainSingle();
            browser.SearchText.Should().Be("Added");
            browser.SelectedAsset.Should().BeNull();
        }
        finally
        {
            browser.StopIndex();
        }

        void WaitForResult(string path)
        {
            Stopwatch elapsed = Stopwatch.StartNew();
            while (browser.Items.Count == 0 && elapsed.ElapsedMilliseconds < 5000)
            {
                Dispatcher.UIThread.RunJobs();
                Thread.Sleep(5);
            }

            browser.Items.Should().ContainSingle().Which.Path.Should().Be(path);
        }
    }

    [Fact]
    public void ScopedQueriesReuseThePaletteSnapshotUntilRefresh()
    {
        _builder.WithFile("Rooms/Cache.slscene");
        _builder.WithFile("Props/Cache.glb");
        AssetBrowserViewModel browser = _builder.Build();
        IReadOnlyList<AssetEntry> files = browser.FindFiles();
        browser.FindFiles("cache.glb").Should().ContainSingle().Which.Path.Should().Be("Props/Cache.glb");
        browser.FindFiles("rooms/cache").Should().ContainSingle().Which.Path.Should().Be("Rooms/Cache.slscene");
        browser.SelectedFolder = browser.Folders[0].Children[0];
        browser.SearchText = "Cache";
        browser.Assets.Should().ContainSingle().Which.Should().BeSameAs(files[0]);
        _builder.WithFile("Props/Cache2.glb");
        browser.Refresh();
        browser.Assets.Should().HaveCount(2);
        browser.FindFiles().Should().HaveCount(3);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DirtySidecarStopsTheWholeGroupEvenBeforeItsFirstSave(bool exists)
    {
        _builder.WithFile("Wall.png");
        if (exists)
        {
            _builder.WithFile("Wall.png.sltexture");
        }

        AssetBrowserViewModel browser = _builder.Build(out UnsavedContent edits);
        byte[] changed = new byte[] { 1 };
        edits.Edit("Wall.png.sltexture", changed);
        browser.SelectedAsset = browser.Assets[0];

        browser.Rename("Floor");

        browser.Status.Should().Contain("Save or discard");
        _builder.Exists("Wall.png").Should().BeTrue();
        _builder.Exists("Floor.png").Should().BeFalse();
        edits.IsUnsaved("Wall.png.sltexture").Should().BeTrue();

        edits.SaveAll();
        browser.Rename("Floor");
        _builder.Exists("Floor.png.sltexture").Should().BeTrue();
        _builder.Exists("Wall.png.sltexture").Should().BeFalse();
    }

    [Fact]
    public void ConfirmedDeleteOfAnImageAlsoDropsItsNeverSavedSettings()
    {
        _builder.WithFile("Wall.png");
        AssetBrowserViewModel browser = _builder.Build(out UnsavedContent edits);
        edits.Edit("Wall.png.sltexture", new byte[] { 1 });
        browser.SelectedAsset = browser.Assets[0];

        browser.Delete();
        edits.SaveAll();

        _builder.Exists("Wall.png.sltexture").Should().BeFalse();
        edits.GetHistory("Wall.png.sltexture").CanUndo.Should().BeFalse();
    }

    [Fact]
    public void RefusesFolderMoveAndRenameButAllowsConfirmedDelete()
    {
        _builder.WithFile("Art/Wall.slmat");
        AssetBrowserViewModel browser = _builder.Build(out UnsavedContent edits);
        byte[] changed = new byte[] { 1 };
        edits.Edit("Art/Wall.slmat", changed);

        browser.MoveTo(browser.Items[0], "Other");
        browser.Status.Should().Contain("Save or discard");
        browser.SelectedFolder = browser.Folders[0].Children[0];
        browser.Rename("Other");
        browser.Status.Should().Contain("Save or discard");
        _builder.Exists("Art/Wall.slmat").Should().BeTrue();
        edits.HasUnsaved.Should().BeTrue();

        browser.Delete();
        edits.HasUnsaved.Should().BeFalse();
        _builder.Exists("Art/Wall.slmat").Should().BeFalse();
    }

    [Fact]
    public void ShowsTheContentFolderAndItsOwnFilesAtFirst()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.glb").WithFile("Scenes/Room.slscene").Build();

        browser.Folders.Should().ContainSingle().Which.Children.Should().ContainSingle().Which.Name.Should().Be("Scenes");
        browser.Assets.Select(static asset => asset.Path).Should().Equal("Room.glb");
    }

    [Fact]
    public void ShowsTheFilesOfTheSelectedFolder()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.glb").WithFile("Scenes/Room.slscene").Build();

        browser.SelectedFolder = browser.Folders[0].Children[0];

        browser.Assets.Select(static asset => asset.Path).Should().Equal("Scenes/Room.slscene");
    }

    [Fact]
    public void TheFilterChipsAreCategoriesOfFileTypes()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.glb").WithFile("Wall.slmat").WithFile("Night.slmood").WithFile("Scenes/Room.slscene").Build();

        browser.SelectedFilter = browser.Filters.Single(static filter => filter.Label == "Art");

        browser.Filters.Select(static filter => filter.Label).Should().Equal("All", "Scenes", "Art", "Animation", "Light", "Sound", "Data", "Code");
        browser.Assets.Select(static asset => asset.Path).Should().Equal("Room.glb", "Wall.slmat");
        browser.Filters[0].IsAll.Should().BeTrue();
        browser.Filters[1].Color.Should().Be(AssetTypes.Scene.Color);
    }

    [Fact]
    public void TheBreadcrumbNamesTheFoldersDownToTheSelectedOne()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Art/Walls/Brick.png").Build();

        browser.SelectedFolder = browser.Folders[0].Children[0].Children[0];

        browser.FolderTrail.Should().Be($"{browser.Folders[0].Name} / Art / ");
        browser.FolderName.Should().Be("Walls");
        browser.SearchHint.Should().Be("Search in Walls");
    }

    [Fact]
    public void ListsTheSubfoldersBeforeTheFilesOfTheSelectedFolder()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.glb").WithFile("Scenes/Room.slscene").WithFile("Moods/Night.slmood").Build();

        browser.Items.Select(static item => item.Path).Should().Equal("Moods", "Scenes", "Room.glb");
        browser.Items[0].Type.Should().Be(AssetTypes.Folder);
    }

    [Fact]
    public void ListsNoFoldersWhileSearching()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.glb").WithFile("Scenes/Room.slscene").Build();

        browser.SearchText = "room";

        browser.Items.Select(static item => item.Path).Should().Equal("Room.glb", "Scenes/Room.slscene");
    }

    [Fact]
    public void RevealsAFileInItsFolder()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Props/Crate.glb").WithFile("Room.glb").Build();

        AssetEntry? revealed = browser.Reveal("Props/Crate.glb");

        browser.SelectedFolder!.Path.Should().Be("Props");
        browser.SelectedAsset.Should().Be(revealed);
        revealed!.Path.Should().Be("Props/Crate.glb");
    }

    [Fact]
    public void RevealsNothingForAMissingFile()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.glb").Build();

        browser.Reveal("Props/Gone.glb").Should().BeNull();
    }

    [Fact]
    public void OpeningAFolderItemShowsItsContents()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Scenes/Room.slscene").Build();
        AssetEntry? opened = null;
        browser.Opened += asset => opened = asset;

        browser.OpenCommand.Execute(browser.Items[0]);

        opened.Should().BeNull();
        browser.SelectedFolder!.Path.Should().Be("Scenes");
        browser.Items.Select(static item => item.Path).Should().Equal("Scenes/Room.slscene");
    }

    [Fact]
    public void GoesBackThroughTheFoldersShown()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Scenes/Old/Room.slscene").Build();
        bool backAtFirst = browser.BackCommand.CanExecute(null);
        browser.SelectedFolder = browser.Folders[0].Children[0];
        browser.SelectedFolder = browser.Folders[0].Children[0].Children[0];

        browser.BackCommand.Execute(null);
        string once = browser.SelectedFolder!.Path;
        browser.BackCommand.Execute(null);

        backAtFirst.Should().BeFalse();
        once.Should().Be("Scenes");
        browser.SelectedFolder!.Path.Should().Be("");
        browser.BackCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public void UpWaitsBelowARootAndTheTreeOpensDownToTheFolder()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Scenes/Old/Room.slscene").Build();
        bool upAtRoot = browser.UpCommand.CanExecute(null);
        AssetFolder old = browser.Folders[0].Children[0].Children[0];

        browser.SelectedFolder = old;

        upAtRoot.Should().BeFalse();
        browser.UpCommand.CanExecute(null).Should().BeTrue();
        browser.FindAncestors(old).Select(static folder => folder.Path).Should().Equal("", "Scenes");
    }

    [Fact]
    public void GoesUpToTheParentFolder()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Scenes/Old/Room.slscene").Build();
        browser.SelectedFolder = browser.Folders[0].Children[0].Children[0];

        browser.UpCommand.Execute(null);

        browser.SelectedFolder!.Path.Should().Be("Scenes");
    }

    [Fact]
    public void MovesAFileIntoAFolder()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.slscene").WithFile("Scenes/Hall.slscene").Build();
        AssetEntry room = browser.Assets[0];

        browser.MoveTo(room, "Scenes");

        browser.Items.Select(static item => item.Path).Should().Equal("Scenes");
        _builder.Exists("Scenes/Room.slscene").Should().BeTrue();
    }

    [Fact]
    public void MovesAFolderIntoAnotherButNeverIntoItself()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Moods/Night.slmood").WithFile("Scenes/Hall.slscene").Build();
        AssetEntry moods = browser.Items[0];

        browser.MoveTo(moods, "Moods");
        browser.Status.Should().NotBeEmpty();
        browser.MoveTo(moods, "Scenes");

        _builder.Exists("Scenes/Moods/Night.slmood").Should().BeTrue();
        browser.Folders[0].Children.Should().ContainSingle().Which.Children.Should().ContainSingle().Which.Path.Should().Be("Scenes/Moods");
    }

    [Fact]
    public void RenamesAndDeletesASelectedFolderItem()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Old/Room.slscene").Build();
        browser.SelectedAsset = browser.Items[0];

        browser.RenameCommand.Execute("New");

        browser.Items.Select(static item => item.Path).Should().Equal("New");
        browser.Folders[0].Children.Should().ContainSingle().Which.Path.Should().Be("New");
        browser.SelectedAsset = browser.Items[0];
        browser.DeleteCommand.Execute(null);
        browser.Items.Should().BeEmpty();
        browser.Folders[0].Children.Should().BeEmpty();
    }

    [Fact]
    public void SearchesAndFiltersEverythingBelowTheSelectedFolder()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.glb").WithFile("Scenes/Room.slscene").WithFile("Scenes/Hall.slscene").Build();

        browser.SelectedFilter = browser.Filters.Single(static filter => filter.Label == "Scenes");
        browser.Assets.Should().HaveCount(2);
        browser.SearchText = "room";

        browser.Assets.Select(static asset => asset.Path).Should().Equal("Scenes/Room.slscene");
    }

    [Fact]
    public void OpeningAnAssetRaisesOpened()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.glb").Build();
        AssetEntry? opened = null;
        browser.Opened += asset => opened = asset;

        browser.OpenCommand.Execute(browser.Assets[0]);

        opened!.Path.Should().Be("Room.glb");
    }

    [Fact]
    public void RefreshFindsNewFiles()
    {
        AssetBrowserViewModel browser = _builder.Build();
        _builder.WithFile("Room.glb");

        browser.RefreshCommand.Execute(null);

        browser.Assets.Should().ContainSingle();
    }

    [Fact]
    public void CreatesAnEmptySceneInTheSelectedFolderAndSelectsIt()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Scenes/Room.slscene").Build();
        browser.SelectedFolder = browser.Folders[0].Children[0];

        browser.Create(AssetTypes.Scene);

        browser.SelectedAsset!.Path.Should().Be("Scenes/New Scene.slscene");
        browser.Assets.Should().Contain(browser.SelectedAsset);
        _builder.ReadFile("Scenes/New Scene.slscene").Should().Contain("\"$schema\": \"../.schemas/scene.schema.json\"").And.Contain("\"entities\": []");
    }

    [Fact]
    public void NumbersANewFileWhoseNameIsTaken()
    {
        AssetBrowserViewModel browser = _builder.Build();

        browser.Create(AssetTypes.Material);
        browser.Create(AssetTypes.Material);

        browser.Assets.Select(static asset => asset.Path).Should().Equal("New Material 2.slmat", "New Material.slmat");
        _builder.ReadFile("New Material.slmat").Should().Contain("\"parameters\": {}");
    }

    [Fact]
    public void GroupsWhatItCreatesSoFlowsSitTogether()
    {
        AssetBrowserViewModel browser = _builder.Build();

        browser.NewChoices.Select(static choice => $"{choice.Group}/{choice.Name}").Should()
            .Equal("/Folder", "/Scene", "/Character", "/Vehicle", "/Prop", "/Act", "Look/Material", "Look/Mood", "Look/Environment", "Look/Lens", "Look/Plant", "Flow/Flow Graph", "Sound/Music", "Sound/Ambience");
    }

    [Fact]
    public void NewCharacterOpensThePopoverAndSelectsTheCharacterItMakes()
    {
        AssetBrowserViewModel browser = _builder.WithBodySkeletons().WithFile("Characters/Note.txt", "").Build();
        browser.SelectedFolder = browser.Folders[0].Children.First(static folder => folder.Name == "Characters");

        browser.NewChoices.Single(static choice => choice.Name == "Character").Run();
        browser.NewCharacter!.Create();

        browser.NewCharacter.Should().BeNull();
        browser.SelectedAsset!.Path.Should().Be("Characters/New Humanoid.slcharacter");
        browser.SelectedAsset.Type.Should().Be(AssetTypes.Character);
    }

    [Fact]
    public void FiltersCharactersWithTheScenes()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Characters/Fox.slcharacter").WithFile("Room.glb").Build();

        browser.SelectedFilter = browser.Filters.Single(static filter => filter.Label == "Scenes");

        browser.Assets.Should().ContainSingle().Which.Path.Should().Be("Characters/Fox.slcharacter");
        browser.Assets[0].Type.Icon.Should().Be("Person");
    }

    [Fact]
    public void AsksTheNameOfWhatOpensInItsCreator()
    {
        AssetBrowserViewModel browser = _builder.Build();
        List<AssetType> asked = new List<AssetType>();
        List<string> opened = new List<string>();
        browser.NameAsked += asked.Add;
        browser.Opened += entry => opened.Add(entry.Path);

        browser.NewChoices.Single(static choice => choice.Name == "Prop").Run();

        asked.Should().Equal(AssetTypes.Prop);
        browser.Assets.Should().BeEmpty();
        browser.FindNewName(AssetTypes.Prop).Should().Be("New Prop");

        browser.Create(AssetTypes.Prop, "a/b");
        browser.Assets.Should().BeEmpty();
        browser.Status.Should().Contain("can't be a file name");

        browser.Create(AssetTypes.Prop, "Cupboard");
        browser.Create(AssetTypes.Prop, "Cupboard");
        opened.Should().Equal("Cupboard.slprop", "Cupboard 2.slprop");
    }

    [Fact]
    public void CreatesFlowGraphsWithAStartNode()
    {
        AssetBrowserViewModel browser = _builder.Build();

        browser.Create(AssetTypes.Flow);

        browser.Assets.Should().ContainSingle().Which.Type.Should().Be(AssetTypes.Flow);
        string text = _builder.ReadFile("New Flow.slflow");
        text.Should().Contain("flow.schema.json").And.Contain("\"type\": \"start\"");
    }

    [Fact]
    public void CreatesMoodsAndFolders()
    {
        AssetBrowserViewModel browser = _builder.Build();

        browser.Create(AssetTypes.Mood);
        browser.Assets.Select(static asset => asset.Path).Should().Equal("New Mood.slmood");

        browser.CreateFolderCommand.Execute(null);

        browser.SelectedFolder!.Path.Should().Be("New Folder");
        browser.Folders[0].Children.Should().ContainSingle();
    }

    [Fact]
    public void TakesAnImagesSettingsAlongWhenItIsRenamedOrDeleted()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Paper.png", "").WithFile("Paper.png.sltexture").Build();
        browser.SelectedAsset = browser.Assets[0];

        browser.RenameCommand.Execute("Linen");

        _builder.Exists("Linen.png.sltexture").Should().BeTrue();
        _builder.Exists("Paper.png.sltexture").Should().BeFalse();
        browser.DeleteCommand.Execute(null);
        _builder.Exists("Linen.png.sltexture").Should().BeFalse();
    }

    [Fact]
    public void TakesAModelsSettingsAlongWhenItIsRenamedOrDeleted()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Fox.glb").WithFile("Fox.glb.slimport").Build();
        browser.SelectedAsset = browser.Assets[0];

        browser.RenameCommand.Execute("Wolf");

        _builder.Exists("Wolf.glb.slimport").Should().BeTrue();
        _builder.Exists("Fox.glb.slimport").Should().BeFalse();
        browser.DeleteCommand.Execute(null);
        _builder.Exists("Wolf.glb.slimport").Should().BeFalse();
    }

    [Fact]
    public void NeverListsSettingsFilesEvenInAnOpenGroup()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Van.slcharacter").WithFile("Van.blend").WithFile("Van.png.sltexture").WithFile("Fox.glb").WithFile("Fox.glb.slimport").Build();
        AssetEntry van = browser.Items.Single(static item => item.Path == "Van.slcharacter");

        browser.ToggleExpandedCommand.Execute(van);

        browser.Items.Select(static item => item.Path).Should().Equal("Fox.glb", "Van.slcharacter", "Van.blend");
    }

    [Fact]
    public void ExpandsAGroupToListItsFilesAfterIt()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Van.slcharacter").WithFile("Van.blend").WithFile("Wall.slmat").Build();

        browser.ToggleExpandedCommand.Execute(browser.Items[0]);

        browser.Items.Select(static item => item.Path).Should().Equal("Van.slcharacter", "Van.blend", "Wall.slmat");
        browser.Items[0].IsExpanded.Should().BeTrue();
        browser.ToggleExpandedCommand.Execute(browser.Items[0]);
        browser.Items.Select(static item => item.Path).Should().Equal("Van.slcharacter", "Wall.slmat");
    }

    [Fact]
    public void RevealsAnOwnedFileByExpandingItsGroup()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Vans/Van.slcharacter").WithFile("Vans/Van.png", "").Build();

        AssetEntry? revealed = browser.Reveal("Vans/Van.png");

        revealed!.Owner.Should().Be("Vans/Van.slcharacter");
        browser.SelectedAsset.Should().Be(revealed);
    }

    [Fact]
    public void RenamesAGroupFromAnyOfItsFiles()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Van.slcharacter").WithFile("Van.blend").WithFile("Van.png", "").WithFile("Van.png.sltexture").Build();
        browser.ToggleExpandedCommand.Execute(browser.Items[0]);
        browser.SelectedAsset = browser.Items[1];

        browser.RenameCommand.Execute("Truck");

        string[] renamed = ["Truck.slcharacter", "Truck.blend", "Truck.png", "Truck.png.sltexture"];
        renamed.Should().AllSatisfy(path => _builder.Exists(path).Should().BeTrue());
        _builder.Exists("Van.blend").Should().BeFalse();
        browser.SelectedAsset!.Path.Should().Be("Truck.slcharacter");
        browser.Items.Select(static item => item.Path).Should().StartWith("Truck.slcharacter", "Truck.blend");
    }

    [Fact]
    public void RefusesToRenameAGroupOverATakenName()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Van.slcharacter").WithFile("Van.blend").WithFile("Truck.blend").Build();
        browser.SelectedAsset = browser.Assets[0];

        browser.RenameCommand.Execute("Truck");

        browser.Status.Should().Be("Truck.blend already exists.");
        _builder.Exists("Van.slcharacter").Should().BeTrue();
        _builder.Exists("Truck.slcharacter").Should().BeFalse();
    }

    [Fact]
    public void MovesAGroupTogether()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Van.slcharacter").WithFile("Van.blend").WithFile("Vans/Old.slcharacter").Build();
        AssetEntry van = browser.Assets[0];

        browser.MoveTo(van, "Vans");

        _builder.Exists("Vans/Van.slcharacter").Should().BeTrue();
        _builder.Exists("Vans/Van.blend").Should().BeTrue();
        _builder.Exists("Van.blend").Should().BeFalse();
    }

    [Fact]
    public void DuplicatesAGroupUnderAFreeName()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Van.slcharacter", "{ \"type\": \"car\" }").WithFile("Van.blend").WithFile("Van 2.blend").Build();
        browser.SelectedAsset = browser.Assets.Single(static asset => asset.Path == "Van.slcharacter");

        browser.DuplicateCommand.Execute(null);

        _builder.ReadFile("Van 3.slcharacter").Should().Be("{ \"type\": \"car\" }");
        _builder.Exists("Van 3.blend").Should().BeTrue();
        _builder.Exists("Van.slcharacter").Should().BeTrue();
        browser.SelectedAsset!.Path.Should().Be("Van 3.slcharacter");
    }

    [Fact]
    public void DeletesAGroupWithItsOwnerAndOneFileOnItsOwn()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Van.slcharacter").WithFile("Van.blend").WithFile("Van.blend1").Build();
        browser.ToggleExpandedCommand.Execute(browser.Items[0]);
        browser.SelectedAsset = browser.Items.Single(static item => item.Path == "Van.blend1");

        browser.DeleteCommand.Execute(null);

        _builder.Exists("Van.blend1").Should().BeFalse();
        _builder.Exists("Van.blend").Should().BeTrue();
        browser.SelectedAsset = browser.Items[0];
        browser.DeleteCommand.Execute(null);
        _builder.Exists("Van.slcharacter").Should().BeFalse();
        _builder.Exists("Van.blend").Should().BeFalse();
    }

    [Fact]
    public void RenamesTheSelectedAssetKeepingItsExtension()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.slscene").Build();
        browser.SelectedAsset = browser.Assets[0];

        browser.RenameCommand.Execute("Hall");

        browser.Assets.Select(static asset => asset.Path).Should().Equal("Hall.slscene");
        browser.SelectedAsset!.Path.Should().Be("Hall.slscene");
    }

    [Fact]
    public void RenamesTheSelectedFolderWhenNoAssetIsSelected()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Old/Room.slscene").Build();
        browser.SelectedFolder = browser.Folders[0].Children[0];

        browser.RenameCommand.Execute("New");

        browser.SelectedFolder!.Path.Should().Be("New");
        browser.Assets.Select(static asset => asset.Path).Should().Equal("New/Room.slscene");
    }

    [Fact]
    public void RefusesANameThatIsTakenOrInvalid()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.slscene").WithFile("Hall.slscene").Build();
        browser.SelectedAsset = browser.Assets[1];

        browser.RenameCommand.Execute("Hall");
        browser.RenameCommand.Execute("a/b");

        browser.Assets.Select(static asset => asset.Path).Should().Equal("Hall.slscene", "Room.slscene");
        browser.Status.Should().NotBeEmpty();
    }

    [Fact]
    public void DeletesTheSelectedAsset()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.slscene").Build();
        browser.SelectedAsset = browser.Assets[0];

        browser.DeleteCommand.Execute(null);

        browser.Assets.Should().BeEmpty();
        _builder.Exists("Room.slscene").Should().BeFalse();
    }

    [Fact]
    public void DeletesAFileAnotherEditorNamesAndListsTheFolderAgain()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Music/Loop.wav").WithFile("Music/Bed.wav").Build();
        browser.SelectedFolder = browser.Folders[0].Children[0];

        browser.DeleteFile("Music/Loop.wav");

        browser.Assets.Select(static asset => asset.Path).Should().Equal("Music/Bed.wav");
        _builder.Exists("Music/Loop.wav").Should().BeFalse();
    }

    [Theory]
    [InlineData("", "Room.glb")]
    [InlineData("Shared", "Shared/Room.glb")]
    public void ShowsTheSourceFoldersOfADevelopmentBuildByTheirContentPaths(string outputFolder, string path)
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.slmodel").WithSourceFile(outputFolder, "Room.glb").Build();

        browser.SelectedFilter = browser.Filters.Single(static filter => filter.Label == "Art");

        browser.Assets.Select(static asset => asset.Path).Should().Equal(path);
    }

    [Fact]
    public void PlaysTheSelectedSoundOnceAndStopsItWhenAskedAgain()
    {
        AssetBrowserViewModel browser = _builder.WithFile("DogBark.slsound").BuildWithSounds();
        browser.SelectedAsset = browser.Assets[0];

        browser.TogglePreview();
        bool playing = browser.IsPreviewPlaying;
        browser.TogglePreview();

        browser.CanPreview.Should().BeTrue();
        playing.Should().BeTrue();
        browser.IsPreviewPlaying.Should().BeFalse();
        _builder.Sounds.Received(1).PlayOnce("DogBark.slsound");
        _builder.Sounds.Received(1).Stop(AssetBrowserViewModelTestsBuilder.PlayedSound);
    }

    [Fact]
    public void PlaysAnAudioFileAsASound()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Bark.wav").BuildWithSounds();
        browser.SelectedAsset = browser.Assets[0];

        browser.TogglePreview();

        _builder.Sounds.Received(1).PlayOnce("Bark.wav");
    }

    [Fact]
    public void HasNothingToPlayForAFileThatIsNotASound()
    {
        AssetBrowserViewModel browser = _builder.WithFile("Room.glb").BuildWithSounds();
        browser.SelectedAsset = browser.Assets[0];

        browser.TogglePreview();

        browser.CanPreview.Should().BeFalse();
        browser.IsPreviewPlaying.Should().BeFalse();
        _builder.Sounds.DidNotReceive().PlayOnce(Arg.Any<string>());
    }

    [Fact]
    public void StopsTheSoundWhenAnotherFileIsSelected()
    {
        AssetBrowserViewModel browser = _builder.WithFile("DogBark.slsound").WithFile("Room.glb").BuildWithSounds();
        browser.SelectedAsset = browser.Assets.Single(static asset => asset.Name == "DogBark");
        browser.TogglePreview();

        browser.SelectedAsset = browser.Assets.Single(static asset => asset.Name == "Room");

        browser.IsPreviewPlaying.Should().BeFalse();
        _builder.Sounds.Received(1).Stop(AssetBrowserViewModelTestsBuilder.PlayedSound);
    }

    [Fact]
    public void ShowsTheSoundStoppedOnceItHasPlayedToItsEnd()
    {
        AssetBrowserViewModel browser = _builder.WithFile("DogBark.slsound").BuildWithSounds();
        browser.SelectedAsset = browser.Assets[0];
        browser.TogglePreview();
        _builder.EndSounds();

        bool following = browser.FollowPreview(TimeSpan.FromSeconds(1));

        following.Should().BeFalse();
        browser.IsPreviewPlaying.Should().BeFalse();
    }

    [Fact]
    public void AClickOnTheSelectedSoundPlaysItOnceTheDoubleClickTimeHasPassed()
    {
        AssetBrowserViewModel browser = _builder.WithFile("DogBark.slsound").BuildWithSounds();
        browser.SelectedAsset = browser.Assets[0];
        TimeSpan doubleClick = TimeSpan.FromMilliseconds(500);

        browser.ClickSelected(TimeSpan.FromSeconds(10), doubleClick);
        bool waiting = browser.FollowPreview(TimeSpan.FromSeconds(10.4));
        bool early = browser.IsPreviewPlaying;
        browser.FollowPreview(TimeSpan.FromSeconds(10.5));

        waiting.Should().BeTrue();
        early.Should().BeFalse();
        browser.IsPreviewPlaying.Should().BeTrue();
        _builder.Sounds.Received(1).PlayOnce("DogBark.slsound");
    }

    [Fact]
    public void ADoubleClickOnTheSelectedSoundOpensItWithoutPlayingIt()
    {
        AssetBrowserViewModel browser = _builder.WithFile("DogBark.slsound").BuildWithSounds();
        browser.SelectedAsset = browser.Assets[0];
        TimeSpan doubleClick = TimeSpan.FromMilliseconds(500);

        browser.ClickSelected(TimeSpan.FromSeconds(10), doubleClick);
        browser.CancelClick();
        bool following = browser.FollowPreview(TimeSpan.FromSeconds(11));

        following.Should().BeFalse();
        _builder.Sounds.DidNotReceive().PlayOnce(Arg.Any<string>());
    }
}
