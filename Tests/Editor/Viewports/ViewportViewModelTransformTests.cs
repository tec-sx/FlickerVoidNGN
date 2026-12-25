using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Viewports;
using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

[Collection(GameCollection.Name)]
public sealed class ViewportViewModelTransformTests : IDisposable
{
    private readonly ViewportViewModelTransformTestsBuilder _builder = new ViewportViewModelTransformTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void GXAndANumberMoveTheSelectionAndAClickKeepsItAsOneStep()
    {
        ViewportViewModel viewport = _builder.Build();
        Entity block = viewport.Scene.Find("Block")!;
        viewport.Selection.Select(block);

        viewport.KeyPressed(ViewportKey.G, ViewportButtons.None).Should().BeTrue();
        bool started = viewport.IsTransforming;
        viewport.KeyPressed(ViewportKey.X, ViewportButtons.None);
        ViewportViewModelTransformTestsBuilder.Type(viewport, "2");
        viewport.PointerPressed(ViewportViewModelTransformTestsBuilder.Middle, ViewportViewModelTransformTestsBuilder.Width, ViewportViewModelTransformTestsBuilder.Height, false, false);
        Vector3 moved = viewport.Scene.GetWorldTransform(block).Position;
        viewport.Scene.History.Undo();

        started.Should().BeTrue();
        viewport.IsTransforming.Should().BeFalse();
        viewport.Scene.Entities.Should().HaveCount(3, "X locked the axis instead of deleting");
        moved.X.Should().BeApproximately(2, 0.0001f);
        moved.Y.Should().BeApproximately(-0.5f, 0.0001f);
        viewport.Scene.GetWorldTransform(block).Position.X.Should().BeApproximately(0, 0.0001f, "one undo put it back");
    }

    [Fact]
    public void EscapePutsATurnBackAndRecordsNothing()
    {
        ViewportViewModel viewport = _builder.Build();
        Entity block = viewport.Scene.Find("Block")!;
        viewport.Selection.Select(block);
        bool couldUndo = viewport.Scene.History.CanUndo;

        viewport.KeyPressed(ViewportKey.R, ViewportButtons.None);
        viewport.KeyPressed(ViewportKey.Z, ViewportButtons.None);
        ViewportViewModelTransformTestsBuilder.Type(viewport, "90");
        Quaternion turned = viewport.Scene.GetWorldTransform(block).Rotation;
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);

        Vector3 facing = Vector3.Transform(Vector3.UnitX, turned);
        facing.Y.Should().BeApproximately(1, 0.0001f, "it turned while typed");
        Quaternion back = viewport.Scene.GetWorldTransform(block).Rotation;
        Vector3 after = Vector3.Transform(Vector3.UnitX, back);
        after.X.Should().BeApproximately(1, 0.0001f);
        viewport.IsTransforming.Should().BeFalse();
        viewport.Scene.History.CanUndo.Should().Be(couldUndo);
    }

    [Fact]
    public void SScalesEveryEntityAboutTheirMiddle()
    {
        ViewportViewModel viewport = _builder.Build();
        Entity block = viewport.Scene.Find("Block")!;
        Entity wedge = viewport.Scene.Find("Wedge")!;
        viewport.Selection.SelectAll(new Entity[] { block, wedge }, block);

        viewport.KeyPressed(ViewportKey.S, ViewportButtons.None);
        ViewportViewModelTransformTestsBuilder.Type(viewport, "2");
        viewport.KeyPressed(ViewportKey.Enter, ViewportButtons.None);

        Transform blockPlace = viewport.Scene.GetWorldTransform(block);
        Transform wedgePlace = viewport.Scene.GetWorldTransform(wedge);
        blockPlace.Position.X.Should().BeApproximately(-1.5f, 0.0001f);
        wedgePlace.Position.X.Should().BeApproximately(4.5f, 0.0001f);
        blockPlace.Scale.Should().Be(new Vector3(2, 2, 2));
    }

    [Fact]
    public void ShiftDMovesTheCopyAndCancellingTheMoveKeepsIt()
    {
        ViewportViewModel viewport = _builder.Build();
        Entity block = viewport.Scene.Find("Block")!;
        viewport.Selection.Select(block);

        viewport.KeyPressed(ViewportKey.D, ViewportButtons.None, ChordModifiers.Shift);
        bool moving = viewport.IsTransforming;
        Entity copy = viewport.Selection.Selected!;
        viewport.KeyPressed(ViewportKey.Y, ViewportButtons.None);
        ViewportViewModelTransformTestsBuilder.Type(viewport, "1");
        viewport.ConfirmTransform();
        Vector3 placed = viewport.Scene.GetWorldTransform(copy).Position;
        viewport.KeyPressed(ViewportKey.D, ViewportButtons.None, ChordModifiers.Shift);
        viewport.CancelTransform();

        moving.Should().BeTrue();
        copy.Should().NotBe(block);
        placed.Y.Should().BeApproximately(0.5f, 0.0001f);
        viewport.Scene.GetWorldTransform(block).Position.Y.Should().BeApproximately(-0.5f, 0.0001f);
        viewport.Scene.Entities.Should().HaveCount(5, "a cancelled move leaves the copy where it was made, as in Blender");
    }

    [Fact]
    public void InAMeshGMovesTheSelectedPointsAndEscapePutsThemBack()
    {
        ViewportViewModel viewport = _builder.Build();
        Entity block = viewport.Scene.Find("Block")!;
        viewport.EnterMesh(block).Should().BeTrue();
        MeshMode mesh = viewport.Mesh!;
        viewport.KeyPressed(ViewportKey.Three, ViewportButtons.None);
        viewport.KeyPressed(ViewportKey.A, ViewportButtons.None);
        Vector3 before = MeshEdit.GetCentre(mesh.Solid, mesh.MeshSelection.Points);

        viewport.KeyPressed(ViewportKey.G, ViewportButtons.None);
        viewport.KeyPressed(ViewportKey.Z, ViewportButtons.None);
        ViewportViewModelTransformTestsBuilder.Type(viewport, "1");
        viewport.KeyPressed(ViewportKey.Enter, ViewportButtons.None);
        Vector3 moved = MeshEdit.GetCentre(mesh.Solid, mesh.MeshSelection.Points);
        viewport.KeyPressed(ViewportKey.G, ViewportButtons.None);
        ViewportViewModelTransformTestsBuilder.Type(viewport, "2");
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);

        Vector3 shift = moved - before;
        shift.Z.Should().BeApproximately(1, 0.0001f);
        shift.X.Should().BeApproximately(0, 0.0001f);
        Vector3 after = MeshEdit.GetCentre(mesh.Solid, mesh.MeshSelection.Points);
        Vector3.Distance(after, moved).Should().BeLessThan(0.0001f, "Escape cancels the move, not the mesh");
        viewport.IsMeshEntered.Should().BeTrue();
    }
}
