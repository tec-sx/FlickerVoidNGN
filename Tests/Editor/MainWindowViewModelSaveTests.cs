using System.Text;

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Documents;
using Straylight.Editor.Materials;

using Ellipse = Avalonia.Controls.Shapes.Ellipse;

namespace Straylight.Editor.Tests;

[Collection(GameCollection.Name)]
public sealed class MainWindowViewModelSaveTests : IDisposable
{
    private readonly MainWindowViewModelTestsBuilder _builder = new MainWindowViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void SaveShownInTheCreatorLeavesTheLevelDirtyUntilSaveAll()
    {
        const string hero = "Characters/Hero.slcharacter";
        MainWindowViewModel main = _builder.WithFile(hero, "{ \"skinning\": { \"maxWeights\": 8 } }").ViewModel;
        EditorScene scene = main.Viewport.Scene;
        string level = scene.Project.GetSourcePath(MainWindowViewModelTestsBuilder.Room);
        string character = _builder.Content.GetFullPath(hero);
        string before = File.ReadAllText(level);
        scene.RenameEntity(scene.Entities[0], "Changed");
        _builder.OpenInBrowser(hero, AssetTypes.Character);
        main.Character!.Skinning.ChooseMaxWeightsCommand.Execute(4);

        main.SaveShownCommand.Execute(null);

        File.ReadAllText(character).Should().Contain("\"maxWeights\": 4");
        File.ReadAllText(level).Should().Be(before);
        main.IsCreatorUnsaved.Should().BeFalse();
        scene.IsUnsaved.Should().BeTrue();
        main.Viewport.Status.Should().Contain(hero);
        main.SaveAll().Should().BeTrue();
        File.ReadAllText(level).Should().Contain("Changed");
        main.Viewport.LeaveCreator();
    }

    [Fact]
    public void DisabledMaterialSaveCannotSaveAnUnrelatedFlow()
    {
        MainWindowViewModel main = _builder.WithFile("Wall.slmat", "{}").WithFile("Bell.slflow", "{}").ViewModel;
        using MaterialEditorViewModel editor = new MaterialEditorViewModel(_builder.Content, null, main.Viewport.Scene.BuiltContent);
        editor.SelectedMaterial = "Wall.slmat";
        EditorDocument document = new EditorDocument("Materials", "Materials", editor, editor.Dispose, editor.SaveCommand);
        main.Documents.Show(document);
        byte[] bytes = Encoding.UTF8.GetBytes("{ \"nodes\": [] }");
        _builder.Content.Edit("Bell.slflow", bytes);
        main.SaveShownCommand.Execute(null);

        main.SaveShownCommand.CanExecute(null).Should().BeFalse();
        _builder.Content.IsUnsaved("Bell.slflow").Should().BeTrue();
        _builder.Content.Edit("Wall.slmat", bytes);
        main.SaveShownCommand.CanExecute(null).Should().BeTrue();
        main.SaveShown();
        _builder.Content.IsUnsaved("Wall.slmat").Should().BeFalse();
        _builder.Content.IsUnsaved("Bell.slflow").Should().BeTrue();
    }

    [Fact]
    public async Task UnsavedButtonListsEditsWithoutSavingAndMarksTheMatchingTabAndTile()
    {
        await HeadlessEditor.Session.Dispatch(CheckUnsaved, CancellationToken.None);
    }

    private void CheckUnsaved()
    {
        const string path = "Bell.slflow";
        MainWindowViewModel main = _builder.WithFile(path, "{}").ViewModel;
        MainWindow window = new MainWindow();
        window.DataContext = main;
        window.Show();
        try
        {
            _builder.OpenInBrowser(path, AssetTypes.Flow);
            main.Assets.Reveal(path);
            if (!main.IsContentOpen)
            {
                main.ToggleContent();
            }
            main.Assets.SearchText = "Bell";
            byte[] changed = Encoding.UTF8.GetBytes("{ \"nodes\": [] }");
            _builder.Content.Edit(path, changed);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Button button = window.GetControl<Button>("UnsavedFiles");
            button.Focus().Should().BeTrue();
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Flyout flyout = (Flyout)button.Flyout!;
            flyout.IsOpen.Should().BeTrue();
            StackPanel panel = (StackPanel)flyout.Content!;
            ListBox files = (ListBox)panel.Children[1];
            files.Items[0].Should().Be(path);
            main.UnsavedCount.Should().Be(1);
            CountDots(window).Should().Be(2);
            Button save = (Button)panel.Children[2];
            save.Focus().Should().BeTrue();
            TopLevel popup = TopLevel.GetTopLevel(save)!;
            popup.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            popup.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            main.UnsavedCount.Should().Be(0);
            CountDots(window).Should().Be(0);
            flyout.IsOpen.Should().BeFalse();
        }
        finally
        {
            window.Close();
        }
    }

    private static int CountDots(Window window)
    {
        int count = 0;
        foreach (Avalonia.Visual visual in window.GetVisualDescendants())
        {
            Ellipse? dot = visual as Ellipse;
            if (dot is not null && dot.IsEffectivelyVisible && dot.Classes.Contains("unsavedDot"))
            {
                count++;
            }
        }

        return count;
    }

    [Fact]
    public void SaveAllReportsTheFailedAssetAndRetriesOnlyPendingFiles()
    {
        const string first = "A.slflow";
        const string second = "B.slflow";
        MainWindowViewModel main = _builder.WithFile(first, "{}").WithFile(second, "{}").ViewModel;
        byte[] changed = Encoding.UTF8.GetBytes("{ \"nodes\": [] }");
        _builder.Content.Edit(first, changed);
        _builder.Content.Edit(second, changed);
        string blocked = _builder.Content.GetFullPath(second + ".tmp");
        Directory.CreateDirectory(blocked);

        main.SaveAll().Should().BeFalse();

        main.Viewport.Status.Should().Contain("B.slflow").And.Contain("built").And.Contain("Retry");
        main.UnsavedPaths.Should().Equal(second);
        main.UnsavedCount.Should().Be(1);
        Encoding.UTF8.GetString(_builder.Content.Read(second)).Should().Contain("\"nodes\": []");
        Directory.Delete(blocked);
        main.SaveAll().Should().BeTrue();
        main.HasUnsavedChanges.Should().BeFalse();
        _builder.Content.GetHistory(second).Undo().Should().BeTrue();
        main.UnsavedPaths.Should().Equal(second);
    }

    [Fact]
    public void FailedSceneSaveBlocksClosingAndSceneReplacement()
    {
        MainWindowViewModel main = _builder.ViewModel;
        EditorScene scene = main.Viewport.Scene;
        scene.RenameEntity(scene.Entities[0], "Changed");
        string blocked = Path.Combine(scene.Project.SourceContent, MainWindowViewModelTestsBuilder.Room + ".tmp");
        Directory.CreateDirectory(blocked);
        main.AskUnsaved = ChooseSave;

        main.SaveAll().Should().BeFalse();
        _builder.OpenInBrowser(MainWindowViewModelTestsBuilder.Hall, AssetTypes.Scene);

        scene.ScenePath.Should().Be(MainWindowViewModelTestsBuilder.Room);
        scene.IsUnsaved.Should().BeTrue();
        main.Viewport.Status.Should().Contain("Can't save");
        Directory.Delete(blocked);
        main.SaveAll().Should().BeTrue();
    }

    private static Task<UnsavedAssetsChoice?> ChooseSave(IReadOnlyList<string> paths)
    {
        return Task.FromResult<UnsavedAssetsChoice?>(UnsavedAssetsChoice.Save);
    }

    [Fact]
    public void RefusesMovingTheOpenSceneFolderAndClosesMovedData()
    {
        const string sound = "Audio/Bell.slsound";
        MainWindowViewModel main = _builder.WithFile(sound, "{}").ViewModel;
        EditorScene scene = main.Viewport.Scene;
        scene.RenameEntity(scene.Entities[0], "Changed");
        AssetEntry folder = new AssetEntry("Scenes", "Scenes", AssetTypes.Folder);
        main.Assets.MoveTo(folder, "Other");
        main.Assets.Status.Should().Contain("Room.slscene");
        scene.IsUnsaved.Should().BeTrue();

        _builder.OpenInBrowser(sound, AssetTypes.Sound);
        main.DataContent.Should().NotBeNull();
        main.Assets.Reveal(sound);
        main.Assets.Rename("Gong");
        main.DataContent.Should().BeNull();
        main.Assets.Reveal("Audio/Gong.slsound").Should().NotBeNull();
    }
}
