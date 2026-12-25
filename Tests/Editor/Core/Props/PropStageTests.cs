using System;
using System.Numerics;

using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Props;
using Straylight.Editor.Props;
using Straylight.Editor.Tests.Props;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Files;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Tests.Props;

[Collection(Straylight.Editor.Tests.GameCollection.Name)]
public sealed class PropStageTests : IDisposable
{
    private readonly PropEditorViewModelTestsBuilder _builder = new PropEditorViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ACupboardIsTheNewBoxWithADrawerDraggedAtItsTopAndADoorClickedOverTheRest()
    {
        PropEditorViewModel editor = _builder.Build();
        PropStage stage = _builder.Stage;

        stage.KeyPressed(ViewportKey.F, ChordModifiers.None).Should().BeTrue();
        _builder.Drag(new Vector3(-0.38f, 0.88f, 0.21f), new Vector3(0.38f, 0.68f, 0.21f));
        int drawer = editor.ChosenPart;
        editor.Slides.Should().BeTrue();
        stage.Tool.Should().Be(PropToolType.Move, "a front is made once and the hand is free again");
        stage.KeyPressed(ViewportKey.D, ChordModifiers.None).Should().BeTrue();
        _builder.Click(new Vector3(0, 0.3f, 0.21f));

        editor.Swings.Should().BeTrue();
        PropFile file = _builder.ReadProp();
        file.Parts[drawer].Joint.Type.Should().Be(PropJointType.Slider);
        file.Parts[drawer].Joint.Axis.Should().Be(Vector3.UnitZ);
        int door = file.FindPart("Door");
        Vector3 size = file.Parts[door].Size;
        size.X.Should().BeInRange(0.75f, 0.8f);
        size.Y.Should().BeInRange(0.6f, 0.7f, "the drawer has the rest");
        file.FindPart("Left side").Should().BeGreaterThan(0, "a full box is hollowed for what opens it");
    }

    [Fact]
    public void ADoorAndADrawerAreMadeInOneStepEachAndUndone()
    {
        PropEditorViewModel editor = _builder.Build();

        _builder.Stage.KeyPressed(ViewportKey.D, ChordModifiers.None);
        _builder.Click(new Vector3(0, 0.45f, 0.21f));
        editor.File.Parts.Length.Should().BeGreaterThan(5);

        _builder.Undo();
        editor.File.Parts.Length.Should().Be(1);
    }

    [Fact]
    public void TheRailShowsTheStagesToolsAndTheOneInHand()
    {
        _builder.Build();
        ToolRailViewModel rail = _builder.Main.Viewport.ToolRail;

        rail.Groups.Count.Should().Be(4);
        rail.Groups[2].Items[0].Name.Should().Be("Door or lid");
        rail.Groups[2].Items[0].Command.Execute(null);

        _builder.Stage.Tool.Should().Be(PropToolType.Door);
        rail.Groups[2].Items[0].IsActive.Should().BeTrue();
    }

    [Fact]
    public void AShapeIsDrawnByItsFootAndThenItsHeight()
    {
        PropEditorViewModel editor = _builder.Build();
        PropStage stage = _builder.Stage;

        stage.KeyPressed(ViewportKey.B, ChordModifiers.None);
        _builder.Drag(new Vector3(-0.2f, 0.9f, 0.1f), new Vector3(0.1f, 0.9f, -0.1f));
        Vector2 foot = _builder.Find(new Vector3(0.1f, 0.9f, -0.1f));
        Vector2 up = _builder.Find(new Vector3(0.1f, 1.1f, -0.1f));
        stage.PointerMoved(foot, PropEditorViewModelTestsBuilder.Width, PropEditorViewModelTestsBuilder.Height);
        stage.PointerMoved(up, PropEditorViewModelTestsBuilder.Width, PropEditorViewModelTestsBuilder.Height);
        stage.PointerPressed(up, PropEditorViewModelTestsBuilder.Width, PropEditorViewModelTestsBuilder.Height);
        stage.PointerReleased();

        editor.File.Parts.Length.Should().Be(2);
        editor.PlaceUp.Should().BeApproximately(90, 0.5);
        editor.SizeAcross.Should().BeApproximately(30, 2);
        editor.SizeUp.Should().BeApproximately(20, 4);
        editor.SizeDeep.Should().BeApproximately(20, 2);
    }

    [Fact]
    public void ASideIsTakenByItsDotAndTheOtherSideStays()
    {
        PropEditorViewModel editor = _builder.Build();
        _builder.Click(new Vector3(0, 0.5f, 0.21f));
        editor.IsPartChosen.Should().BeTrue();

        _builder.Stage.KeyPressed(ViewportKey.S, ChordModifiers.None);
        _builder.Drag(new Vector3(0.4f, 0.45f, 0), new Vector3(0.6f, 0.45f, 0));

        editor.SizeAcross.Should().BeApproximately(100, 2);
        editor.PlaceAcross.Should().BeApproximately(10, 1);
        _builder.Undo();
        editor.SizeAcross.Should().Be(80);
    }

    [Fact]
    public void ALightIsPutWhereOneClicksAndRidesWhatMoves()
    {
        PropEditorViewModel editor = _builder.Build("Wardrobe");

        _builder.Stage.KeyPressed(ViewportKey.L, ChordModifiers.None);
        _builder.Click(new Vector3(0.2f, 0.7f, 0.3f));

        editor.IsLightChosen.Should().BeTrue();
        int helper = editor.ChosenHelper;
        int rides = editor.File.Helpers[helper].Part;
        rides.Should().BeGreaterThanOrEqualTo(0, "it is on a door");
        editor.File.Parts[rides].Joint.Type.Should().Be(PropJointType.Hinge);
    }

    [Fact]
    public void ItIsTriedAndStandsAgainAsItWas()
    {
        PropEditorViewModel editor = _builder.Build("Crate");
        PropStage stage = _builder.Stage;
        string before = _builder.ReadText();
        _builder.Show();

        stage.KeyPressed(ViewportKey.T, ChordModifiers.None).Should().BeTrue();
        stage.Trial.IsRunning.Should().BeTrue();
        _builder.Run(0.3f);
        stage.Trial.Knock();
        _builder.Run(0.5f);
        PropTable props = _builder.Main.Viewport.Scene.Game.Modules.Get<PropsExtension>().Props;
        Entity prop;
        stage.Trial.FindProps(out prop);
        _builder.Main.Viewport.Scene.Game.Transforms.GetWorldPosition(prop).Length().Should().BeGreaterThan(0.05f);
        stage.Trial.Light();
        stage.Trial.IsBurning.Should().BeTrue();
        stage.Trial.Pour();
        stage.Trial.IsBurning.Should().BeFalse();
        stage.Trial.Light();
        stage.Trial.IsBurning.Should().BeFalse("it is wet");
        stage.Trial.Break();
        stage.Trial.IsBroken.Should().BeTrue();

        stage.Trial.PutBack();
        _builder.Show();
        stage.Trial.IsRunning.Should().BeTrue();
        stage.Trial.IsBroken.Should().BeFalse();
        stage.KeyPressed(ViewportKey.Escape, ChordModifiers.None).Should().BeTrue("it ends the trial and not the creator");
        _builder.Show();

        stage.Trial.FindProps(out prop);
        props.Has(prop).Should().BeTrue();
        _builder.Main.Viewport.Scene.Game.Transforms.GetWorldPosition(prop).Length().Should().BeLessThan(0.01f);
        _builder.ReadText().Should().Be(before);
        editor.IsUnsaved.Should().BeFalse();
    }

    [Fact]
    public void InTheTrialAClickOpensADoor()
    {
        PropEditorViewModel editor = _builder.Build("Wardrobe");
        PropStage stage = _builder.Stage;
        _builder.Show();

        stage.KeyPressed(ViewportKey.T, ChordModifiers.None);
        _builder.Run(0.2f);
        _builder.Click(new Vector3(-0.2f, 0.7f, 0.3f));
        _builder.Run(2);

        Entity prop;
        PropTable? props = stage.Trial.FindProps(out prop);
        int door = props!.Parts.FindFirst(prop);
        props.Parts.GetShare(prop, door).Should().BeGreaterThan(0.9f);
        editor.IsUnsaved.Should().BeFalse();
    }

    [Fact]
    public void ThroughTheViewportTheSecondOfTwoQuickClicksShutsTheDoorTheFirstOpened()
    {
        _builder.Build("Wardrobe");
        PropStage stage = _builder.Stage;
        ViewportViewModel viewport = _builder.Main.Viewport;
        Vector2 at = _builder.Find(new Vector3(-0.2f, 0.7f, 0.3f));
        const int Width = PropEditorViewModelTestsBuilder.Width;
        const int Height = PropEditorViewModelTestsBuilder.Height;
        _builder.Show();
        stage.Try(true);

        viewport.PointerPressed(at, Width, Height, false, false);
        viewport.PointerReleased();

        Entity prop;
        PropTable? props = stage.Trial.FindProps(out prop);
        int door = props!.Parts.FindFirst(prop);
        props.Parts.IsOpen(prop, door).Should().BeTrue();
        _builder.Run(0.1f);
        props.Parts.GetShare(prop, door).Should().BeGreaterThan(0.05f);

        viewport.DoubleClicked(at, Width, Height, false);
        viewport.PointerReleased();

        props.Parts.IsOpen(prop, door).Should().BeFalse();
    }
}
