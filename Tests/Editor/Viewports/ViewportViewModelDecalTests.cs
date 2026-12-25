using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Paint;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Viewports;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Volumes;

using SceneEntity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

public sealed class ViewportViewModelDecalTests : IDisposable
{
    private const string Poster = ViewportViewModelDecalTestsBuilder.Poster;
    private const string Stain = ViewportViewModelDecalTestsBuilder.Stain;

    // A crate a metre wide, half a metre deep and two high, turned a quarter; its top is at 2.
    private const string Crate = "{ \"id\": \"0000000000000002\", \"name\": \"Crate\", \"transform\": { \"position\": [2, 1, 1], \"rotation\": [0, 0.7071068, 0, 0.7071068], \"scale\": [0.25, 1, 0.5] }, \"meshLook\": { \"mesh\": \"Models/Box.glb\" } }";
    private const string Old = "{ \"id\": \"0000000000000003\", \"name\": \"Old poster\", \"parent\": \"0000000000000001\", \"transform\": { \"position\": [-2, 2, 0.25], \"rotation\": [0, 0, 0.258819, 0.9659258], \"scale\": 2 }, \"volume\": { \"size\": [0.36, 0.54, 0.05] }, \"decal\": { \"material\": \"Materials/Poster.slmat\", \"opacity\": 0.7, \"order\": 3 } }";

    private static readonly Vector3 Middle = new Vector3(0, 2, 0);
    private static readonly Vector3 Beside = new Vector3(1, 1, 0);

    private readonly ViewportViewModelDecalTestsBuilder _builder = new ViewportViewModelDecalTestsBuilder();

    [Fact]
    public void TheOneInHandLiesUnderThePointerAsItWouldBeLaid()
    {
        ViewportViewModel viewport = _builder.Build();

        _builder.MoveTo(Middle);
        Entity decal = _builder.FindDecal();
        DecalDescription held = _builder.Game.Graphics!.Decals.Get(decal);

        viewport.Paint.Tool!.Name.Should().Be("Decal");
        viewport.Status.Should().Be("Click to lay Poster. Ctrl+wheel sizes it, Alt+wheel turns it, with Shift in small steps.");
        held.Material!.Name.Should().Be(Poster);
        IsNear(_builder.Game.Transforms.GetWorldPosition(decal), Middle).Should().BeTrue();
        IsNear(_builder.Point(decal, Vector3.UnitZ), Vector3.UnitZ).Should().BeTrue("it faces the way the wall does");
        IsNear(_builder.Point(decal, Vector3.UnitY), Vector3.UnitY).Should().BeTrue();
        IsNear(_builder.Measure(decal), new Vector3(1, 1.5f, 0.3f)).Should().BeTrue("its picture is two by three");
        _builder.Game.Transforms.GetParent(decal).Should().Be(_builder.FindShown("Wall"));
        viewport.Scene.Entities.Should().ContainSingle("it is not in the scene");
        _builder.Paint.CountSteps().Should().Be(0);

        _builder.MoveTo(Beside);
        IsNear(_builder.Game.Transforms.GetWorldPosition(_builder.FindDecal()), Beside).Should().BeTrue();

        // Above the wall there is nothing to lie on.
        _builder.MoveTo(new Vector3(0, 5, 0));
        _builder.ListDecals().Should().BeEmpty();
    }

    [Fact]
    public void AClickMakesItAnEntityOfTheSceneInOneStepWithoutLoadingTheSceneAgain()
    {
        ViewportViewModel viewport = _builder.Build();
        Entity wall = _builder.FindShown("Wall");

        _builder.Click(Middle);

        SceneEntity laid = _builder.Find("Poster");
        laid.Entry.ToJsonString().Should().Be("{\"name\":\"Poster\",\"parent\":\"0000000000000001\",\"transform\":{\"position\":[0,2,0.25]},"
            + "\"volume\":{\"shape\":\"box\",\"size\":[1,1.5,0.3]},\"decal\":{\"material\":\"Materials/Poster.slmat\"},\"id\":\"" + laid.Id + "\"}");
        viewport.Selection.Selected.Should().BeSameAs(laid);
        _builder.FindDecal().Should().Be(_builder.FindShown("Poster"), "the one in hand gives way to the one laid");
        _builder.FindShown("Wall").Should().Be(wall, "the scene is not loaded again");
        viewport.Scene.History.UndoName.Should().Be("Decal");

        viewport.Scene.History.Undo();
        _builder.ListDecals().Should().BeEmpty();
        _builder.FindShown("Wall").Should().Be(wall);
        viewport.Scene.Entities.Should().ContainSingle();

        viewport.Scene.History.Redo();
        _builder.FindDecal().Should().Be(_builder.FindShown("Poster"));
        _builder.Paint.CountSteps().Should().Be(1);
    }

    [Fact]
    public void ASecondClickInTheSamePlaceLaysNoneOverTheFirstAndTheNextOneIsInHandAsThePointerGoesOn()
    {
        ViewportViewModel viewport = _builder.Build();

        _builder.Click(Middle);
        _builder.Click(Middle);
        int inOnePlace = viewport.Scene.Entities.Count;
        _builder.MoveTo(Beside);
        List<Entity> gone = _builder.ListDecals();
        _builder.Click(Beside);

        inOnePlace.Should().Be(2);
        gone.Should().HaveCount(2);
        viewport.Scene.Entities.Select(entity => entity.Name).Should().Equal("Wall", "Poster", "Poster 2");
        _builder.ListDecals().Should().HaveCount(2);

        // Another size is one more to look at there.
        _builder.Scroll(1, ChordModifiers.Ctrl);
        _builder.ListDecals().Should().HaveCount(3);
    }

    [Fact]
    public void TheWheelAndTheBracketsSizeAndTurnIt()
    {
        _builder.Build();
        DecalToolSettings settings = _builder.Settings;
        _builder.MoveTo(Middle);

        _builder.Scroll(1, ChordModifiers.Ctrl);
        settings.Width.Should().BeApproximately(1.1, 1e-6);
        _builder.Scroll(-1, ChordModifiers.Ctrl | ChordModifiers.Shift);
        settings.Width.Should().BeApproximately(1.1 / 1.02, 1e-3);
        _builder.Paint.Press(ViewportKey.BracketLeft);
        settings.Width.Should().BeApproximately(1 / 1.02, 1e-3);
        _builder.Paint.Press(ViewportKey.BracketRight);
        settings.Width.Should().BeApproximately(1.1 / 1.02, 1e-3);

        settings.Turn = 175;
        _builder.Scroll(2, ChordModifiers.Alt);
        settings.Turn.Should().Be(-175, "it goes on round");
        _builder.Scroll(-5, ChordModifiers.Alt | ChordModifiers.Shift);
        Math.Abs(settings.Turn).Should().Be(180);
        settings.Turn = 90;
        settings.Width = 2;
        settings.Depth = 0.1;
        _builder.Paint.Update();

        Entity decal = _builder.FindDecal();
        IsNear(_builder.Measure(decal), new Vector3(2, 3, 0.1f)).Should().BeTrue();
        IsNear(_builder.Point(decal, Vector3.UnitY), -Vector3.UnitX).Should().BeTrue();
        _builder.Viewport.Scroll(1, ChordModifiers.Shift).Should().BeFalse("that is the camera's");
    }

    [Fact]
    public void ItHangsOnWhatItLiesOnAndIsAsLargeAsItWasWhateverTheScaleOfThat()
    {
        ViewportViewModel viewport = _builder.Build(Crate);
        viewport.Camera.LookAt(new Vector3(2, 1, 1), 0.4f, -0.6f, 6);
        _builder.Settings.Turn = 30;

        _builder.MoveTo(new Vector3(2.1f, 2, 1.05f));
        Entity shown = _builder.FindDecal();
        Vector3 shownSize = _builder.Measure(shown);
        Vector3 shownTop = _builder.Point(shown, Vector3.UnitY);
        _builder.Click(new Vector3(2.1f, 2, 1.05f));

        Entity laid = _builder.FindDecal();
        _builder.Find("Poster").ParentId.Should().Be("0000000000000002");
        IsNear(shownSize, new Vector3(1, 1.5f, 0.3f)).Should().BeTrue();
        IsNear(_builder.Measure(laid), shownSize).Should().BeTrue();
        IsNear(_builder.Point(laid, Vector3.UnitY), shownTop).Should().BeTrue();
        IsNear(_builder.Point(laid, Vector3.UnitZ), Vector3.UnitY).Should().BeTrue("it lies on the crate's top");
        IsNear(_builder.Game.Transforms.GetWorldPosition(laid), new Vector3(2.1f, 2, 1.05f)).Should().BeTrue();

        // What it hangs on takes it along.
        Transform crate = viewport.Scene.GetWorldTransform(_builder.Find("Crate"));
        crate.Position += Vector3.UnitX;
        viewport.Scene.SetWorldTransform(_builder.Find("Crate"), in crate);
        _builder.Paint.RunFrame();
        IsNear(_builder.Game.Transforms.GetWorldPosition(_builder.FindShown("Poster")), new Vector3(3.1f, 2, 1.05f)).Should().BeTrue();
    }

    [Fact]
    public void TheTilesAreTheScenesDecalsOnWhatTheyLieOnThenTheOneInHandThenThePicker()
    {
        const string Board = "{ \"id\": \"0000000000000004\", \"name\": \"Board\", \"transform\": { \"position\": [2, 1, 0.5] }, \"solid\": { \"box\": [1, 1, 0.1], \"material\": \"" + ViewportViewModelPaintTestsBuilder.Brick + "\" } }";
        const string Spot = "{ \"id\": \"0000000000000005\", \"name\": \"Spot\", \"transform\": { \"position\": [2, 1.5, 0.55] }, \"volume\": { \"size\": [0.5, 0.5, 0.2] }, \"decal\": { \"material\": \"Materials/Stain.slmat\" } }";
        ViewportViewModel viewport = _builder.BuildWithBrush(Spot + ", " + Old + ", " + Board);
        viewport.TakeTool(ViewportModeType.Paint, _builder.Tool);
        DecalToolSettings settings = _builder.Settings;

        _builder.Paint.Update();
        string taken = settings.Material;
        settings.Material = ViewportViewModelPaintTestsBuilder.Stone;
        for (int frame = 0; frame < 3; frame++)
        {
            _builder.Paint.Update();
        }

        taken.Should().Be(Stain, "the first of them is in hand when nothing is");
        settings.Tiles.Select(tile => tile.Name).Should().Equal("Stain", "Poster", "Stone");
        settings.Tiles.Select(tile => tile.HasNumber).Should().AllBeEquivalentTo(false);
        settings.Tiles.Select(tile => tile.IsChosen).Should().Equal(false, false, true);
        settings.Tiles.Select(tile => tile.Under).Should().Equal(ViewportViewModelPaintTestsBuilder.Brick, string.Empty, string.Empty);
        settings.Tiles.Should().OnlyContain(tile => tile.Picture != null);
        settings.Cells[^1].Should().BeSameAs(settings.Picker);
        settings.PickerName.Should().Be("Other");
    }

    [Fact]
    public void EachMaterialKeepsItsOwnAndStartsAsTheLastOfItInTheScene()
    {
        ViewportViewModel viewport = _builder.BuildWithBrush(Old);
        viewport.TakeTool(ViewportModeType.Paint, _builder.Tool);
        _builder.Paint.Update();
        DecalToolSettings settings = _builder.Settings;

        settings.Material.Should().Be(Poster, "the scene has it");
        settings.Width.Should().BeApproximately(0.72, 1e-6);
        settings.Depth.Should().BeApproximately(0.1, 1e-6);
        settings.Opacity.Should().Be(70);
        settings.Turn.Should().Be(0, "only what is taken over keeps its turn");
        settings.Turn = 12;

        settings.Material = Stain;
        settings.Width.Should().Be(1);
        settings.Depth.Should().Be(0.3);
        settings.Turn.Should().Be(0);
        settings.Opacity.Should().Be(100);
        settings.Width = 3;

        settings.Material = Poster;
        settings.Width.Should().BeApproximately(0.72, 1e-6);
        settings.Turn.Should().Be(12);
        settings.Material = Stain;
        settings.Width.Should().Be(3);

        settings.Material = Poster;
        _builder.Click(Beside);
        _builder.Find("Poster").Entry["decal"]!.ToJsonString().Should().Be("{\"material\":\"Materials/Poster.slmat\",\"opacity\":0.7,\"order\":3}");
    }

    [Fact]
    public void TabTakesASelectedDecalOverAsItLies()
    {
        ViewportViewModel viewport = _builder.BuildWithBrush(Old);
        viewport.Paint.Choose(null);
        viewport.Selection.Select(_builder.Find("Old poster"));

        _builder.Paint.Press(ViewportKey.Tab);

        viewport.Paint.Tool.Should().BeSameAs(_builder.Tool);
        _builder.Settings.Material.Should().Be(Poster);
        _builder.Settings.Width.Should().BeApproximately(0.72, 1e-6);
        _builder.Settings.Turn.Should().BeApproximately(30, 0.1);
        _builder.Settings.Opacity.Should().Be(70);
    }

    [Fact]
    public void WithRandomTurnEachOneLaidHasItsOwnAndTheOneInHandShowsIt()
    {
        ViewportViewModel viewport = _builder.Build();
        _builder.Settings.TurnsAtRandom = true;
        HashSet<double> turns = new HashSet<double>();

        for (int index = 0; index < 6; index++)
        {
            Vector3 place = new Vector3(-2 + (index * 0.7f), 2, 0);
            _builder.MoveTo(place);
            double turn = _builder.Settings.Turn;
            List<Entity> decals = _builder.ListDecals();
            Vector3 shown = _builder.Point(decals[^1], Vector3.UnitY);
            _builder.Click(place);
            turns.Add(turn);
            Entity laid = _builder.FindShown(viewport.Selection.Selected!.Name);
            IsNear(_builder.Point(laid, Vector3.UnitY), shown).Should().BeTrue();
        }

        turns.Should().HaveCountGreaterThan(3);
    }

    [Fact]
    public void OnTheGroundItHangsOnThatAndLiesAsOneSeesIt()
    {
        ViewportViewModel viewport = _builder.Build();
        viewport.ChooseLandscape();
        viewport.LandscapeTools.CreateGround();
        _builder.Paint.RunFrame();
        viewport.TakeTool(ViewportModeType.Paint, _builder.Tool);
        viewport.Camera.LookAt(new Vector3(0, 0, 5), MathF.PI, -0.9f, 8);
        Vector3 place = new Vector3(1, 0, 6);

        _builder.Click(place);

        SceneEntity laid = _builder.Find("Poster");
        Entity shown = _builder.FindShown("Poster");
        laid.ParentId.Should().Be(_builder.Find("Ground").Id);
        IsNear(_builder.Game.Transforms.GetWorldPosition(shown), place).Should().BeTrue();
        IsNear(_builder.Point(shown, Vector3.UnitZ), Vector3.UnitY).Should().BeTrue();
        IsNear(_builder.Point(shown, Vector3.UnitY), Vector3.UnitZ).Should().BeTrue("it is seen from the other side");
        IsNear(_builder.Measure(shown), new Vector3(1, 1.5f, 0.3f)).Should().BeTrue();
    }

    [Fact]
    public void OnAPartTheGameMadeItHangsOnTheThingUnlessThePartMovesByItself()
    {
        ViewportViewModel viewport = _builder.Build(Crate);
        Entity crate = _builder.FindShown("Crate");
        Entity lid = _builder.Game.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = new Vector3(-1, 0, 0);
        _builder.Game.Transforms.Add(lid, in place, Entity.None);
        _builder.Game.Graphics!.Meshes.Add(lid, _builder.Game.Graphics.Meshes.GetMesh(crate)!, default, default);

        _builder.Click(new Vector3(-1, 0.5f, 1));
        string ofNothing = viewport.Status;

        // Under the crate it is as flat as that: its front is a quarter of a metre before its middle.
        _builder.Game.Transforms.SetParent(lid, crate);
        _builder.Game.Transforms.SetWorld(lid, new Vector3(-1, 0, 1), _builder.Game.Transforms.GetWorldRotation(crate));
        _builder.Game.Transforms.SetCarrier(lid, CarrierReason.Mover, true);
        Vector3 onLid = new Vector3(-1, 0.5f, 1.25f);
        _builder.Click(onLid);
        string moving = viewport.Status;
        int ghosts = _builder.ListDecals().Count;
        _builder.Game.Transforms.SetCarrier(lid, CarrierReason.Mover, false);
        _builder.Click(onLid);

        ofNothing.Should().Be("The game made this itself: a decal hangs on what is in the scene.");
        moving.Should().Be("Crate has a part here that moves by itself and is not in the scene, so nothing can hang on it.");
        ghosts.Should().Be(0);
        _builder.Find("Poster").ParentId.Should().Be("0000000000000002");
        _builder.Paint.CountSteps().Should().Be(1);
    }

    [Fact]
    public void WithNothingToLayAClickSaysSo()
    {
        ViewportViewModel viewport = _builder.Build();

        _builder.Settings.Material = ViewportViewModelDecalTestsBuilder.Broken;
        _builder.Click(Middle);
        string broken = viewport.Status;
        viewport.Paint.Choose(null);
        viewport.Paint.Choose(_builder.Tool);
        _builder.Settings.Material = string.Empty;
        _builder.Paint.PressAt(Middle);
        viewport.PointerReleased();
        string none = viewport.Status;
        _builder.Click(new Vector3(0, 5, 0));

        broken.Should().Contain("Materials/Broken.slmat");
        none.Should().Be("Pick what to lay first, on the right.");
        viewport.Toasts.Items.Count.Should().Be(2, "a click beside everything is no mistake");
        viewport.Scene.Entities.Should().ContainSingle();
        _builder.Paint.CountSteps().Should().Be(0);
    }

    [Fact]
    public void AClickSelectsADecalAndTheNextOneWhatLiesBeneathIt()
    {
        const string Label = "{ \"id\": \"0000000000000005\", \"name\": \"Label\", \"parent\": \"0000000000000001\", \"transform\": { \"position\": [-2, 2, 0.25] }, \"volume\": { \"size\": [0.4, 0.4, 0.3] }, \"decal\": { \"material\": \"Materials/Stain.slmat\", \"order\": 4 } }";
        ViewportViewModel viewport = _builder.BuildWithBrush(Old + ", " + Label);
        Vector3 place = new Vector3(-2.15f, 1.85f, 0);
        List<string> clicked = new List<string>();
        viewport.Scene.View.Resize(ViewportViewModelPaintTestsBuilder.Width, ViewportViewModelPaintTestsBuilder.Height);

        viewport.ChooseComposition();
        for (int click = 0; click < 4; click++)
        {
            clicked.Add(ClickOn(place));
        }

        viewport.Paint.Choose(null);
        viewport.ChoosePaint();
        viewport.Paint.Choose(null);
        string inPaint = ClickOn(place);
        viewport.ChooseGreybox();
        string inGreybox = ClickOn(place);

        clicked.Should().Equal("Label", "Old poster", "Wall", "Label");
        inPaint.Should().Be("Old poster", "with no tool in hand a click selects there too, on from the label");
        inGreybox.Should().Be("Wall", "Greybox sees its shapes alone");
    }

    [Fact]
    public void ADoubleClickOnADecalStaysWithIt()
    {
        ViewportViewModel viewport = _builder.BuildWithBrush(Old);
        viewport.Scene.View.Resize(ViewportViewModelPaintTestsBuilder.Width, ViewportViewModelPaintTestsBuilder.Height);
        viewport.ChooseComposition();
        Vector3 place = new Vector3(-2.15f, 1.85f, 0);

        string first = ClickOn(place);
        Vector2 pixel = viewport.Camera.Project(place, ViewportViewModelPaintTestsBuilder.Width, ViewportViewModelPaintTestsBuilder.Height);
        viewport.DoubleClicked(pixel, ViewportViewModelPaintTestsBuilder.Width, ViewportViewModelPaintTestsBuilder.Height, false);

        first.Should().Be("Old poster");
        viewport.Selection.Selected!.Name.Should().Be("Old poster");
        viewport.IsComposition.Should().BeTrue("the wall beneath is a shape, which a double click would enter");
    }

    [Fact]
    public void OnlyTheSelectedDecalShowsItsBox()
    {
        ViewportViewModel viewport = _builder.BuildWithBrush(Old);
        viewport.ChooseComposition();
        OverlayBuilder overlay = new OverlayBuilder();

        viewport.Selection.Select(null);
        viewport.BuildOverlay(overlay, ViewportViewModelPaintTestsBuilder.Height);
        int without = overlay.Vertices.Length;
        int icons = overlay.Icons.Length;
        viewport.Selection.Select(_builder.Find("Old poster"));
        viewport.BuildOverlay(overlay, ViewportViewModelPaintTestsBuilder.Height);

        without.Should().Be(0);
        icons.Should().Be(0);
        overlay.Vertices.Length.Should().BeGreaterThanOrEqualTo(12 * 6, "a line of two triangles for each of its edges");
    }

    [Fact]
    public void ItGoesWithTheToolThePointerAndTheGamePlayed()
    {
        ViewportViewModel viewport = _builder.Build();

        _builder.MoveTo(Middle);
        viewport.PointerLeft();
        _builder.Paint.Update();
        int left = _builder.ListDecals().Count;

        _builder.MoveTo(Middle);
        _builder.Paint.Press(ViewportKey.Escape);
        int putDown = _builder.ListDecals().Count;
        bool isSelecting = viewport.Paint.Tool is null;

        _builder.Paint.Press(ViewportKey.D);
        _builder.MoveTo(Middle);
        int again = _builder.ListDecals().Count;
        viewport.ChooseComposition();
        int elsewhere = _builder.ListDecals().Count;

        viewport.TakeTool(ViewportModeType.Paint, _builder.Tool);
        _builder.MoveTo(Middle);
        viewport.Play();
        int played = _builder.ListDecals().Count;
        viewport.StopPlaying();
        _builder.Paint.RunFrame();
        _builder.MoveTo(Middle);

        left.Should().Be(0);
        putDown.Should().Be(0);
        isSelecting.Should().BeTrue();
        again.Should().Be(1);
        elsewhere.Should().Be(0);
        played.Should().Be(0, "the game is played as the scene is");
        _builder.ListDecals().Should().ContainSingle("the tool is in hand still");
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    // What is selected after a click there.
    private string ClickOn(Vector3 place)
    {
        _builder.Click(place);
        SceneEntity? selected = _builder.Viewport.Selection.Selected;
        return selected is null ? string.Empty : selected.Name;
    }

    private static bool IsNear(Vector3 found, Vector3 wanted)
    {
        return Vector3.Distance(found, wanted) < 2e-3f;
    }
}
