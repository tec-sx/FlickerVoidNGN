using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Viewports;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

[Collection(GameCollection.Name)]
public sealed class ViewportViewModelKeysTests : IDisposable
{
    private const string Block = "{ \"id\": \"0000000000000003\", \"name\": \"Block\", \"transform\": { \"position\": [0, -0.5, 0] }, \"solid\": { \"box\": [1, 1, 1] } }";

    private const string Wedge = "{ \"id\": \"0000000000000005\", \"name\": \"Wedge\", \"transform\": { \"position\": [3, -0.5, 0] }, \"solid\": { \"box\": [1, 1, 1] } }";

    private const string Scene = ViewportViewModelGreyboxTestsBuilder.Lamp + ", " + Block + ", " + Wedge;

    private readonly ViewportViewModelGreyboxTestsBuilder _builder = new ViewportViewModelGreyboxTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ASelectsEveryEntityAltANoneAndCtrlIInverts()
    {
        ViewportViewModel viewport = _builder.Build(Scene);
        Entity lamp = viewport.Scene.Find("Lamp")!;

        viewport.KeyPressed(ViewportKey.A, ViewportButtons.None).Should().BeTrue();
        int all = viewport.Selection.Entities.Count;
        viewport.KeyPressed(ViewportKey.A, ViewportButtons.None, ChordModifiers.Alt);
        int none = viewport.Selection.Entities.Count;
        viewport.Selection.Select(lamp);
        viewport.KeyPressed(ViewportKey.I, ViewportButtons.None, ChordModifiers.Ctrl);

        all.Should().Be(3);
        none.Should().Be(0);
        viewport.Selection.Entities.Should().HaveCount(2);
        viewport.Selection.Contains(lamp).Should().BeFalse();
    }

    [Fact]
    public void InGreyboxASelectsOnlyTheShapes()
    {
        ViewportViewModel viewport = _builder.Build(Scene);
        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None, ChordModifiers.Ctrl);

        viewport.KeyPressed(ViewportKey.A, ViewportButtons.None);

        viewport.Selection.Entities.Should().HaveCount(2);
        viewport.Selection.Contains(viewport.Scene.Find("Lamp")!).Should().BeFalse();
    }

    [Fact]
    public void HHidesTheSelectionShiftHTheRestAndAltHShowsThemSelected()
    {
        ViewportViewModel viewport = _builder.Build(Scene);
        Entity lamp = viewport.Scene.Find("Lamp")!;
        Entity block = viewport.Scene.Find("Block")!;
        Entity wedge = viewport.Scene.Find("Wedge")!;
        viewport.Selection.Select(block);

        viewport.KeyPressed(ViewportKey.H, ViewportButtons.None);
        bool blockHidden = viewport.Scene.IsHidden(block);
        int leftSelected = viewport.Selection.Entities.Count;
        viewport.Selection.Select(wedge);
        viewport.KeyPressed(ViewportKey.H, ViewportButtons.None, ChordModifiers.Shift);
        bool lampHidden = viewport.Scene.IsHidden(lamp);
        bool wedgeShown = !viewport.Scene.IsHidden(wedge);
        viewport.KeyPressed(ViewportKey.H, ViewportButtons.None, ChordModifiers.Alt);

        blockHidden.Should().BeTrue();
        leftSelected.Should().Be(0, "what is hidden is let go");
        lampHidden.Should().BeTrue();
        wedgeShown.Should().BeTrue();
        viewport.Scene.IsHidden(block).Should().BeFalse();
        viewport.Scene.IsHidden(lamp).Should().BeFalse();
        viewport.Selection.Entities.Should().HaveCount(3, "the shown are selected beside the selection, as in Blender");
    }

    [Fact]
    public void XAndDeleteBothDeleteAndShiftDDuplicates()
    {
        ViewportViewModel viewport = _builder.Build(Scene);
        viewport.Selection.Select(viewport.Scene.Find("Block")!);

        viewport.KeyPressed(ViewportKey.D, ViewportButtons.None, ChordModifiers.Shift);
        int afterCopy = viewport.Scene.Entities.Count;
        viewport.KeyPressed(ViewportKey.X, ViewportButtons.None);
        int afterX = viewport.Scene.Entities.Count;
        viewport.Selection.Select(viewport.Scene.Find("Wedge")!);
        viewport.KeyPressed(ViewportKey.Delete, ViewportButtons.None);

        afterCopy.Should().Be(4);
        afterX.Should().Be(3, "the copy was selected and deleted");
        viewport.Scene.Entities.Should().HaveCount(2);
    }

    [Fact]
    public void NumpadZeroTogglesTheGameViewAndHomeFramesEverything()
    {
        ViewportViewModel viewport = _builder.Build(Scene);
        viewport.Camera.LookAt(new Vector3(40, 0, 40), 0, 0, 2);
        Vector3 before = viewport.Camera.Pivot;

        viewport.KeyPressed(ViewportKey.NumPadZero, ViewportButtons.None);
        bool gameView = viewport.IsGameView;
        viewport.KeyPressed(ViewportKey.NumPadZero, ViewportButtons.None);
        viewport.KeyPressed(ViewportKey.Home, ViewportButtons.None);

        gameView.Should().BeTrue();
        viewport.IsGameView.Should().BeFalse();
        Vector3.Distance(viewport.Camera.Pivot, before).Should().BeGreaterThan(10, "the camera moved to the scene");
    }

    [Fact]
    public void TabStepsThroughGreyboxAndMeshAndEscapeClearsOnlyTheCurrentSelection()
    {
        ViewportViewModel viewport = _builder.Build(Scene);
        Entity block = viewport.Scene.Find("Block")!;
        Entity wedge = viewport.Scene.Find("Wedge")!;
        Entity lamp = viewport.Scene.Find("Lamp")!;
        viewport.Selection.SelectAll(new Entity[] { lamp, block, wedge }, block);

        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None);
        viewport.IsGreybox.Should().BeTrue();
        viewport.IsMeshEntered.Should().BeFalse();
        viewport.Selection.Entities.Should().Equal(block, wedge);
        viewport.Selection.Selected.Should().BeSameAs(block);
        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None);
        viewport.IsMeshEntered.Should().BeTrue();
        viewport.Mesh!.SelectAll();
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        viewport.Mesh!.MeshSelection.Points.Should().BeEmpty();
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        viewport.IsMeshEntered.Should().BeTrue();
        viewport.Selection.Selected.Should().BeSameAs(block);

        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None);
        viewport.IsMeshEntered.Should().BeFalse();
        viewport.IsGreybox.Should().BeTrue();
        viewport.Selection.Entities.Should().Equal(block);
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        viewport.Selection.Entities.Should().BeEmpty();
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        viewport.IsGreybox.Should().BeTrue();
        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None);
        viewport.IsComposition.Should().BeTrue();
        viewport.SelectAllEntities(false);
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        viewport.Selection.Entities.Should().BeEmpty();
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        viewport.IsComposition.Should().BeTrue();
    }

    [Fact]
    public void EscapeCancelsTheGizmoDragBeforeClearingTheSceneSelection()
    {
        ViewportViewModel viewport = _builder.Build(Scene);
        Entity block = viewport.Scene.Find("Block")!;
        viewport.Selection.Select(block);
        Vector3 start = viewport.Scene.GetWorldTransform(block).Position;
        float length = viewport.Gizmo.GetHandleLength(viewport.Camera, start, 480);
        Vector3 handle = start + Vector3.UnitX * (length * 0.7f);
        Vector2 from = viewport.Camera.Project(handle, 640, 480);
        Vector2 to = viewport.Camera.Project(handle + Vector3.UnitX, 640, 480);
        viewport.PointerPressed(from, 640, 480);
        viewport.PointerMoved(to, 640, 480);
        viewport.Gizmo.IsDragging.Should().BeTrue();
        viewport.Scene.GetWorldTransform(block).Position.Should().NotBe(start);
        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None);
        viewport.IsComposition.Should().BeTrue();
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        viewport.PointerReleased();
        viewport.Scene.GetWorldTransform(block).Position.Should().Be(start);
        viewport.Selection.Selected.Should().BeSameAs(block);
        viewport.Scene.History.CanUndo.Should().BeFalse();
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        viewport.Selection.Entities.Should().BeEmpty();
    }

    [Fact]
    public void TabDropsALightAndEmptyGreyboxReturnsToComposition()
    {
        ViewportViewModel viewport = _builder.Build(Scene);
        viewport.Selection.Select(viewport.Scene.Find("Lamp")!);
        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None);
        viewport.IsGreybox.Should().BeTrue();
        viewport.Selection.Entities.Should().BeEmpty();
        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None);
        viewport.IsComposition.Should().BeTrue();
        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None);
        viewport.IsGreybox.Should().BeTrue();
    }

    [Fact]
    public void InAMeshTheSelectionAndHidingKeysWorkOnItsParts()
    {
        ViewportViewModel viewport = _builder.Build(Scene);
        viewport.EnterMesh(viewport.Scene.Find("Block")!).Should().BeTrue();
        MeshMode mesh = viewport.Mesh!;
        viewport.KeyPressed(ViewportKey.Three, ViewportButtons.None);

        viewport.KeyPressed(ViewportKey.A, ViewportButtons.None);
        int all = mesh.MeshSelection.Faces.Count;
        viewport.KeyPressed(ViewportKey.H, ViewportButtons.None);
        int hidden = mesh.MeshSelection.HiddenFaces.Count;
        int entities = viewport.Scene.Entities.Count;
        viewport.KeyPressed(ViewportKey.H, ViewportButtons.None, ChordModifiers.Alt);

        all.Should().Be(6);
        hidden.Should().Be(6);
        entities.Should().Be(3, "the scene's entities stay as they were");
        mesh.MeshSelection.HiddenFaces.Should().BeEmpty();
        mesh.MeshSelection.Faces.Should().HaveCount(6);
        viewport.IsMeshEntered.Should().BeTrue();
    }
}
