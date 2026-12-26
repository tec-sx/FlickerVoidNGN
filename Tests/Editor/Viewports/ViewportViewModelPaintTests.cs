using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Paint;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Viewports;
using Straylight.Engine.Graphics.Scene;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

public sealed class ViewportViewModelPaintTests : IDisposable
{
    private const string WallFile = "Scenes/Yard/Wall.slcoat";

    private const string Crate = "{ \"id\": \"0000000000000002\", \"name\": \"Crate\", \"transform\": { \"position\": [2, 0.5, 1], \"scale\": [0.5, 0.5, 0.5] }, \"meshLook\": { \"mesh\": \"Models/Box.glb\" } }";

    private static readonly Vector3 Middle = new Vector3(0, 2, 0);
    private static readonly Vector3 Beside = new Vector3(-2, 2, 0);

    private readonly ViewportViewModelPaintTestsBuilder _builder = new ViewportViewModelPaintTestsBuilder();

    [Fact]
    public void PaintComesWithItsBrushInHandAndEscapePutsItDown()
    {
        ViewportViewModel viewport = _builder.Build();

        viewport.IsPaint.Should().BeTrue();
        viewport.Mode.Should().BeSameAs(viewport.Paint);
        viewport.Paint.Tool!.Name.Should().Be("Paint");
        viewport.ToolChips.Select(item => item.Name).Should().Equal("Paint", "Erase", "Smooth");
        viewport.ToolRail.Groups[1].Items[0].IsActive.Should().BeTrue();
        viewport.Scene.View.IsFlat.Should().BeFalse("Paint shows the scene as the game draws it");
        viewport.Status.Should().Be("Drag to paint Brick. Ctrl erases, Shift smooths, [ and ] size the brush.");

        _builder.Press(ViewportKey.Escape);

        viewport.IsPaint.Should().BeTrue("Escape never leaves a mode");
        viewport.Paint.Tool.Should().BeNull();
        _builder.Press(ViewportKey.E);
        viewport.Paint.Tool!.Name.Should().Be("Erase");
    }

    [Fact]
    public void AFirstStrokeGivesTheThingItsPaintItsLayerAndItsFileInOneStep()
    {
        ViewportViewModel viewport = _builder.Build();

        _builder.Hold(Middle, 0.5f);

        Entity wall = _builder.Find("Wall");
        wall.Entry["coat"]!.ToJsonString().Should().Be("{\"file\":\"Scenes/Yard/Wall.slcoat\",\"layers\":[\"Engine/Rendering/Materials/Brick.slmat\"]}");
        viewport.Selection.Selected.Should().BeSameAs(wall);
        _builder.ReadWall(1, 0, 2).Should().BeGreaterThan(200);
        _builder.ReadWall(1, 0.55f, 2).Should().BeInRange(1, 200, "it fades out over half its radius");
        _builder.ReadWall(1, 1, 2).Should().Be(0);
        _builder.ListUnsaved().Should().Equal(WallFile);
        _builder.CountSteps().Should().Be(1);
        viewport.Scene.History.UndoName.Should().Be("Paint");
    }

    [Fact]
    public void UndoTakesTheFirstStrokeWithItsLayerAndFileAndRedoBringsThemBack()
    {
        _builder.Build();
        _builder.Hold(Middle, 0.5f);
        int painted = _builder.ReadWall(1, 0, 2);

        _builder.Undo();
        bool isWorn = _builder.Find("Wall").Entry["coat"] is not null;
        string[] undone = _builder.ListUnsaved();
        _builder.Redo();

        isWorn.Should().BeFalse();
        undone.Should().BeEmpty("nothing in the scene names the file");
        _builder.ReadWall(1, 0, 2).Should().Be(painted);
        _builder.ListUnsaved().Should().Equal(WallFile);
    }

    [Fact]
    public void ASecondStrokeAddsToTheSamePaintAsAStepOfItsOwn()
    {
        _builder.Build();
        _builder.Hold(Middle, 0.5f);
        int first = _builder.ReadWall(1, 0, 2);

        _builder.Hold(Beside, 0.5f);
        int second = _builder.ReadWall(1, -2, 2);
        _builder.Undo();
        int undone = _builder.ReadWall(1, -2, 2);
        int kept = _builder.ReadWall(1, 0, 2);
        _builder.Redo();

        _builder.FindFile("Wall").Should().Be(WallFile);
        second.Should().BeGreaterThan(200);
        undone.Should().Be(0);
        kept.Should().Be(first);
        _builder.ReadWall(1, -2, 2).Should().Be(second);
        _builder.CountSteps().Should().Be(2);
    }

    [Fact]
    public void ADragComesToTheSamePaintInFewFramesAndInMany()
    {
        _builder.Build();
        Vector3 from = new Vector3(-2, 2, 0);
        Vector3 to = new Vector3(2, 2, 0);

        _builder.Drag(from, to, 4);
        int fewAtQuarter = _builder.ReadWall(1, -1, 2);
        int fewAtMiddle = _builder.ReadWall(1, 0, 2);
        int above = _builder.ReadWall(1, 0, 3);

        // Four frames of a sixtieth lay little, but the same all along.
        fewAtQuarter.Should().BeGreaterThan(2);
        fewAtMiddle.Should().BeInRange(fewAtQuarter - 4, fewAtQuarter + 4);
        above.Should().Be(0);
    }

    [Fact]
    public void CtrlErasesShiftSmoothsAndTheToolsDoTheSameWithoutThem()
    {
        ViewportViewModel viewport = _builder.Build();
        _builder.Hold(Middle, 1);
        _builder.Hold(Beside, 1);

        viewport.HoldModifiers(ChordModifiers.Ctrl);
        _builder.Hold(Middle, 1);
        viewport.HoldModifiers(ChordModifiers.None);
        _builder.Press(ViewportKey.E);
        _builder.Hold(Beside, 1);

        _builder.ReadWall(1, 0, 2).Should().BeLessThan(10);
        _builder.ReadWall(1, -2, 2).Should().BeLessThan(10);
        _builder.CountSteps().Should().Be(4);

        _builder.Press(ViewportKey.P);
        viewport.Paint.Falloff = 0;
        _builder.Hold(Middle, 1);
        int edge = _builder.ReadWall(1, 0.75f, 2);
        _builder.Press(ViewportKey.S);
        _builder.Hold(new Vector3(0.7f, 2, 0), 1);
        int smoothed = _builder.ReadWall(1, 0.75f, 2);
        edge.Should().Be(0);
        smoothed.Should().BeGreaterThan(20);
    }

    [Fact]
    public void AnotherLayerIsAddedByItsFirstStampAndCtrlOfTheEraserTakesAllOfThem()
    {
        ViewportViewModel viewport = _builder.Build();
        _builder.Hold(Middle, 0.5f);
        _builder.Settings.Material = ViewportViewModelPaintTestsBuilder.Stone;

        _builder.Hold(Middle, 0.5f);
        int second = _builder.ReadWall(2, 0, 2);
        int[] layers = new int[] { _builder.Mode.Coats.FindLayer(_builder.Find("Wall"), ViewportViewModelPaintTestsBuilder.Brick), _builder.Mode.Coats.FindLayer(_builder.Find("Wall"), ViewportViewModelPaintTestsBuilder.Stone) };
        _builder.CountSteps().Should().Be(2);
        _builder.Press(ViewportKey.One);
        string chosen = _builder.Settings.Material;
        _builder.Press(ViewportKey.E);
        viewport.HoldModifiers(ChordModifiers.Ctrl);
        _builder.Hold(Middle, 1);
        viewport.HoldModifiers(ChordModifiers.None);

        layers.Should().Equal(1, 2);
        second.Should().BeGreaterThan(200);
        chosen.Should().Be(ViewportViewModelPaintTestsBuilder.Brick, "1 takes the first layer of what is selected in hand");
        _builder.ReadWall(1, 0, 2).Should().BeLessThan(10);
        _builder.ReadWall(2, 0, 2).Should().BeLessThan(10);
    }

    [Fact]
    public void AStrokeStaysOnTheThingItBeganOn()
    {
        _builder.Build(ViewportViewModelPaintTestsBuilder.Wall + ", " + Crate);

        // Along the wall and over the crate, which stands before it, and on.
        _builder.Drag(new Vector3(0, 0.5f, 0), new Vector3(2, 0.5f, 1.5f), 30);

        _builder.Find("Crate").Entry["coat"].Should().BeNull();
        _builder.ReadWall(1, 0.5f, 0.5f).Should().BeGreaterThan(50);
        _builder.Hold(new Vector3(2, 0.5f, 1.5f), 0.5f);
        _builder.FindFile("Crate").Should().Be("Scenes/Yard/Crate.slcoat");
        _builder.Read("Crate", 1, new Vector3(2, 0.5f, 1.5f), 4).Should().BeGreaterThan(200);
    }

    [Fact]
    public void TheBrushAndItsRingLeaveOutTheFloorBehindTheWall()
    {
        // 30 cm behind the wall's front begins the floor of a room, 20 cm lower than the brush, and one looks down on it.
        const string Outer = "{ \"id\": \"0000000000000001\", \"name\": \"Wall\", \"transform\": { \"position\": [0, 0, -0.15] }, \"solid\": { \"box\": [6, 4, 0.3] } }";
        const string Floor = "{ \"id\": \"0000000000000006\", \"name\": \"Floor\", \"parent\": \"0000000000000001\", \"transform\": { \"position\": [0, 1.7, -2.15] }, \"solid\": { \"box\": [6, 0.1, 4] } }";
        ViewportViewModel viewport = _builder.Build(Outer + ", " + Floor);
        OverlayBuilder overlay = new OverlayBuilder();

        _builder.MoveTo(Middle);
        viewport.BuildOverlay(overlay, ViewportViewModelPaintTestsBuilder.Height);
        _builder.Hold(Middle, 1);

        overlay.Vertices.Length.Should().BeGreaterThan(300, "the ring lies on the wall");
        foreach (OverlayVertex vertex in overlay.Vertices)
        {
            vertex.Position.Z.Should().BeGreaterThan(-0.1f);
        }

        _builder.ReadWall(1, 0, 1.8f).Should().BeGreaterThan(200);
        _builder.Read("Wall", 1, new Vector3(0, 1.8f, -0.35f), 2).Should().Be(0);
    }

    [Fact]
    public void ASelectedParentTakesThePaintOfAllThatHangsUnderIt()
    {
        const string House = "{ \"id\": \"0000000000000003\", \"name\": \"House\", \"transform\": { \"position\": [0, 0, 0] } }";
        const string Left = "{ \"id\": \"0000000000000004\", \"name\": \"Left\", \"parent\": \"0000000000000003\", \"transform\": { \"position\": [-1.5, 0, -0.25] }, \"solid\": { \"box\": [3, 4, 0.5] } }";
        const string Right = "{ \"id\": \"0000000000000005\", \"name\": \"Right\", \"parent\": \"0000000000000003\", \"transform\": { \"position\": [1.5, 0, -0.25] }, \"solid\": { \"box\": [3, 4, 0.5] } }";
        ViewportViewModel viewport = _builder.Build(House + ", " + Left + ", " + Right);

        viewport.Selection.Select(_builder.Find("House"));
        _builder.Drag(new Vector3(-1, 2, 0), new Vector3(1, 2, 0), 60);

        _builder.FindFile("House").Should().Be("Scenes/Yard/House.slcoat");
        _builder.Find("Left").Entry["coat"].Should().BeNull();
        _builder.Read("House", 1, new Vector3(-0.5f, 2, 0), 4).Should().BeGreaterThan(50);
        _builder.Read("House", 1, new Vector3(0.5f, 2, 0), 4).Should().BeGreaterThan(50);

        // From now on its paint is found from either half, whatever is selected.
        viewport.Selection.Select(null);
        _builder.Hold(new Vector3(1, 1, 0), 0.5f);
        viewport.Selection.Selected.Should().BeSameAs(_builder.Find("House"));
        _builder.Read("House", 1, new Vector3(1, 1, 0), 4).Should().BeGreaterThan(200);
    }

    [Fact]
    public void ACopyGetsPaintOfItsOwnWithItsFirstStroke()
    {
        ViewportViewModel viewport = _builder.Build();
        _builder.Hold(Middle, 0.5f);
        int before = _builder.ReadWall(1, 0, 2);
        Entity copy = viewport.Scene.DuplicateEntity(_builder.Find("Wall"))!;
        Straylight.Framework.Entities.Transform place = viewport.Scene.GetLocalTransform(copy);
        place.Position.Z += 1;
        viewport.Scene.SetLocalTransform(copy, in place);
        _builder.RunFrame();

        _builder.Hold(new Vector3(-1, 2, 1), 0.5f);

        _builder.FindFile("Wall").Should().Be(WallFile);
        _builder.FindFile(copy.Name).Should().Be("Scenes/Yard/Wall 2.slcoat");
        _builder.Read(copy.Name, 1, new Vector3(-1, 2, 1), 4).Should().BeGreaterThan(200);
        _builder.Read(copy.Name, 1, new Vector3(0, 2, 1), 4).Should().Be(before, "it starts with what it was copied with");
        _builder.ReadWall(1, -1, 2).Should().Be(0);
        _builder.ListUnsaved().Should().Equal("Scenes/Yard/Wall 2.slcoat", WallFile);
    }

    [Fact]
    public void EscapeDropsTheStrokeWithAllItAdded()
    {
        ViewportViewModel viewport = _builder.Build();
        _builder.Hold(Middle, 0.5f);
        int before = _builder.ReadWall(1, 0, 2);

        _builder.PressAt(Beside);
        _builder.Wait(0.5f);
        int meanwhile = _builder.ReadWall(1, -2, 2);
        _builder.Press(ViewportKey.Escape);
        viewport.PointerReleased();
        _builder.RunFrame();

        meanwhile.Should().BeGreaterThan(200, "a stroke shows while it is drawn");
        _builder.ReadWall(1, -2, 2).Should().Be(0);
        _builder.ReadWall(1, 0, 2).Should().Be(before);
        viewport.Paint.Tool.Should().NotBeNull("Escape drops the stroke first");
        _builder.CountSteps().Should().Be(1);
    }

    [Fact]
    public void SavingWritesTheSceneAndItsPaintAndDiscardingGoesBackToThem()
    {
        ViewportViewModel viewport = _builder.Build();
        _builder.Hold(Middle, 0.5f);

        viewport.Save();
        byte[] saved = File.ReadAllBytes(_builder.FullPath(WallFile));
        string scene = _builder.ReadSavedScene();
        string[] afterSave = _builder.ListUnsaved();
        _builder.Hold(Beside, 0.5f);
        string[] afterStroke = _builder.ListUnsaved();
        _builder.Undo();
        string[] afterUndo = _builder.ListUnsaved();
        _builder.Redo();
        _builder.Content.Discard(WallFile);
        _builder.RunFrame();

        scene.Should().Contain(WallFile);
        using (MemoryStream stream = new MemoryStream(saved))
        {
            Coat.Read(stream).Count.Should().BeGreaterThan(0);
        }

        afterSave.Should().BeEmpty();
        afterStroke.Should().Equal(WallFile);
        afterUndo.Should().BeEmpty("the paint is what the disk has again");
        _builder.ReadWall(1, -2, 2).Should().Be(0);
        _builder.ReadWall(1, 0, 2).Should().BeGreaterThan(200);
    }

    [Fact]
    public void LayersAreTakenAwayAndMovedWithTheirPaintAndUndone()
    {
        _builder.Build();
        _builder.Hold(Middle, 0.5f);
        _builder.Settings.Material = ViewportViewModelPaintTestsBuilder.Stone;
        _builder.Hold(Beside, 0.5f);
        Entity wall = _builder.Find("Wall");
        CoatDocument coats = _builder.Mode.Coats;

        coats.MoveLayer(wall, 2, 1);
        _builder.RunFrame();
        string[] moved = coats.GetLayers(wall).ToArray();
        int stone = _builder.ReadWall(1, -2, 2);
        int brick = _builder.ReadWall(2, 0, 2);
        coats.RemoveLayer(wall, 1);
        _builder.RunFrame();
        string[] left = coats.GetLayers(wall).ToArray();
        int brickAlone = _builder.ReadWall(1, 0, 2);
        int stoneGone = _builder.ReadWall(1, -2, 2);
        _builder.Undo();
        _builder.Undo();

        moved.Should().Equal(ViewportViewModelPaintTestsBuilder.Stone, ViewportViewModelPaintTestsBuilder.Brick);
        stone.Should().BeGreaterThan(200);
        brick.Should().BeGreaterThan(200);
        left.Should().Equal(ViewportViewModelPaintTestsBuilder.Brick);
        brickAlone.Should().Be(brick);
        stoneGone.Should().Be(0);
        coats.GetLayers(wall).Should().Equal(ViewportViewModelPaintTestsBuilder.Brick, ViewportViewModelPaintTestsBuilder.Stone);
        _builder.ReadWall(1, 0, 2).Should().Be(brick);
        _builder.ReadWall(2, -2, 2).Should().Be(stone);
    }

    [Fact]
    public void LettingCtrlGoInTheMiddleOfAStrokePaintsOnWithTheLayer()
    {
        ViewportViewModel viewport = _builder.Build();
        _builder.Hold(Middle, 0.5f);
        _builder.Settings.Material = ViewportViewModelPaintTestsBuilder.Stone;

        viewport.HoldModifiers(ChordModifiers.Shift);
        _builder.PressAt(Beside);
        _builder.Wait(0.2f);
        int smoothing = _builder.Mode.Coats.GetLayers(_builder.Find("Wall")).Count;
        viewport.HoldModifiers(ChordModifiers.None);
        _builder.Wait(0.5f);
        viewport.PointerReleased();

        smoothing.Should().Be(1, "smoothing adds no layer");
        _builder.Mode.Coats.GetLayers(_builder.Find("Wall")).Should().Equal(ViewportViewModelPaintTestsBuilder.Brick, ViewportViewModelPaintTestsBuilder.Stone);
        _builder.ReadWall(2, -2, 2).Should().BeGreaterThan(200);
        _builder.CountSteps().Should().Be(2, "a press to its release is one step");
    }

    [Fact]
    public void AFifthLayerInOneSpotIsRefusedOnceAStrokeAndLeavesTheOthers()
    {
        ViewportViewModel viewport = _builder.Build();
        string[] materials = new string[] { "Brick", "Stone", "Plaster", "Wood", "Concrete" };
        foreach (string material in materials)
        {
            _builder.Settings.Material = "Engine/Rendering/Materials/" + material + ".slmat";
            _builder.Hold(Middle, 0.3f);
        }

        viewport.Toasts.Items.Count.Should().Be(1);
        viewport.Status.Should().Be("There is no room for Concrete here: 4 other layers lie in this spot. Erase one of them first.");
        _builder.ReadWall(5, 0, 2).Should().Be(0);
        _builder.ReadWall(4, 0, 2).Should().BeGreaterThan(100);
    }

    [Fact]
    public void WhatMovesByItselfOrTheGameMadeKeepsNoPaintAndSaysSo()
    {
        ViewportViewModel viewport = _builder.Build(ViewportViewModelPaintTestsBuilder.Wall + ", " + Crate);
        Straylight.Framework.Game game = viewport.Scene.Game;
        Straylight.Framework.Entities.Entity crate = _builder.Viewport.Scene.FindShown(_builder.Find("Crate"));
        Straylight.Framework.Entities.Transform place = Straylight.Framework.Entities.Transform.Identity;
        place.Position = new Vector3(-6, 0, 2);
        Straylight.Framework.Entities.Entity lid = game.Entities.Create();
        game.Transforms.Add(lid, in place, crate);
        game.Graphics!.Meshes.Add(lid, game.Graphics.Meshes.GetMesh(crate)!, default, default);
        game.Transforms.SetCarrier(lid, Straylight.Framework.Entities.CarrierReason.Mover, true);
        _builder.Update();

        // The lid is a metre wide around (-1, 0.5, 2).
        _builder.Hold(new Vector3(-1, 0.5f, 2.5f), 0.2f);
        string moving = viewport.Status;
        game.Transforms.SetParent(lid, Straylight.Framework.Entities.Entity.None);
        game.Transforms.SetLocal(lid, new Straylight.Framework.Entities.Transform { Position = new Vector3(-1, 1, 1), Rotation = Quaternion.Identity, Scale = Vector3.One });
        _builder.Update();
        _builder.Hold(new Vector3(-1, 1, 2), 0.2f);

        moving.Should().Be("Crate has a part here that moves by itself and is not in the scene, so its paint can't be kept.");
        viewport.Status.Should().Be("The game made this itself: paint is kept for what is in the scene.");
        _builder.CountSteps().Should().Be(0);
    }

    [Fact]
    public void WhatCannotBePaintedSaysWhy()
    {
        ViewportViewModel viewport = _builder.Build();
        _builder.Press(ViewportKey.E);

        _builder.Hold(Middle, 0.5f);

        viewport.Toasts.Items.Count.Should().Be(1, "once a stroke");
        viewport.Status.Should().Be("Wall has no Brick painted on it.");
        _builder.Find("Wall").Entry["coat"].Should().BeNull();
        _builder.CountSteps().Should().Be(0);
        _builder.Press(ViewportKey.P);
        _builder.Settings.Material = string.Empty;
        _builder.Hold(Middle, 0.5f);
        viewport.Status.Should().StartWith("Pick a layer");
        _builder.CountSteps().Should().Be(0);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
