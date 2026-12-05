using System.Numerics;
using System.Text.Json.Nodes;

using FlickerVoid.Editor.Assets;
using FlickerVoid.Editor.Assets.Characters;
using FlickerVoid.Editor.Viewports;

namespace FlickerVoid.Editor.Tests;

/// <summary>The Character Tool in the editor's window: what undo, redo and save act on among the files it shows.</summary>
public sealed class MainWindowViewModelCharacterTests : IDisposable
{
    private const string Hero = "Characters/Hero.fvcharacter";
    private const string Move = "Animations/Hero/Move.fvblend";
    private const int Width = 800;
    private const int Height = 600;

    private readonly MainWindowViewModelTestsBuilder _builder = new();

    public MainWindowViewModelCharacterTests()
    {
        _builder.WriteFile(Hero, """{ "$format": 1 }""");
        _builder.WriteFile(Move, """{ "examples": [] }""");
        _builder.WriteFile("Animations/Hero/Walk.fvclip", """{ "source": "Characters/Hero.glb#Walk", "loop": true }""");
        _builder.OpenInBrowser(Hero, AssetTypes.Character);
    }

    private MainWindowViewModel ViewModel => _builder.ViewModel;

    private CharacterToolViewModel Tool => ViewModel.Character!;

    [Fact]
    public void CtrlZFollowsTheFileLastEditedAndCtrlSSavesEveryFileEdited()
    {
        Tool.Document.Edit(static json => json["skinning"] = new JsonObject { ["maxWeights"] = 8 });
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Move");
        Tool.BlendSpace!.AddExample("Animations/Hero/Walk.fvclip", new Vector2(1, 0));
        bool edited = ViewModel.IsCreatorUnsaved;
        string undoing = ViewModel.UndoTip;

        ViewModel.Undo();
        ViewModel.Viewport.Save();

        edited.Should().BeTrue("the breadcrumb's dot shows an edit of any file the tool shows");
        undoing.Should().Contain("Edit Move", "Ctrl+Z undoes the blend space's edit, the last made, not the character's");
        _builder.ReadFile(Move).Should().NotContain("Walk.fvclip");
        _builder.ReadFile(Hero).Should().Contain("maxWeights", "Ctrl+S saves the character's file with the rest");
        ViewModel.IsCreatorUnsaved.Should().BeFalse();
    }

    [Fact]
    public void UndoingTheCharactersEditShowsItsFileAsBefore()
    {
        Tool.Document.Edit(static json => json["skinning"] = new JsonObject { ["maxWeights"] = 2 });
        int edited = Tool.Document.File.Skinning.MaxWeights;

        ViewModel.Undo();

        edited.Should().Be(2);
        Tool.Document.File.Skinning.MaxWeights.Should().NotBe(2);
        _builder.Scene.IsUnsaved.Should().BeFalse("the Character Tool never edits the level");
    }

    [Fact]
    public void TheViewMovesTheCharacterIntoTheRightHalfWhileTheBlendSpacesGraphCoversTheLeft()
    {
        ViewportViewModel viewport = ViewModel.Viewport;
        Vector3 looked = viewport.Camera.Pivot;

        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Move");
        viewport.UpdateBuilding(0, Width, Height, 1);
        Vector2 beside = viewport.Camera.Project(looked, Width, Height);
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Walk");
        viewport.UpdateBuilding(0, Width, Height, 1);
        Vector2 back = viewport.Camera.Project(looked, Width, Height);

        beside.X.Should().BeApproximately(Width * 3 / 4f, 0.5f, "the graph covers the left half");
        back.X.Should().BeApproximately(Width / 2f, 0.5f);
    }

    public void Dispose() => _builder.Dispose();
}
