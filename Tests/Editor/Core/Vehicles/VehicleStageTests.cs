using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Vehicles;
using Straylight.Editor.Tests.Vehicles;
using Straylight.Editor.Vehicles;

namespace Straylight.Editor.Core.Tests.Vehicles;

[Collection(Straylight.Editor.Tests.GameCollection.Name)]
public sealed class VehicleStageTests : IDisposable
{
    private const int Width = 800;
    private const int Height = 600;

    private readonly VehicleEditorViewModelTestsBuilder _builder = new VehicleEditorViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AWheelDraggedAlongMovesItsAxleInOneUndoStep()
    {
        VehicleEditorViewModel editor = _builder.Build("SmallCar");
        double before = editor.Wheelbase;
        LookFromTheSide();
        VehicleHandle wheel = VehicleHandle.Get(editor.File, 0);
        Vector3 from = wheel.GetPlace(editor.File);

        Drag(from, from + new Vector3(0, 0, 0.4f));

        editor.Wheelbase.Should().BeApproximately(before + 0.4, 0.03);
        editor.IsAxleChosen.Should().BeTrue();
        _builder.Undo();
        editor.Wheelbase.Should().Be(before);
    }

    [Fact]
    public void AClickOnItsBodyChoosesTheSmallestPartUnderIt()
    {
        VehicleEditorViewModel editor = _builder.Build("SmallCar");
        LookFromTheSide();

        Vector2 pixel = Find(new Vector3(0.8f, 0.7f, 0.35f));
        _builder.Stage.PointerPressed(pixel, Width, Height);
        _builder.Stage.PointerReleased();

        editor.IsPartChosen.Should().BeTrue();
        editor.IsDoorChosen.Should().BeTrue();
    }

    [Fact]
    public void ATestDriveMovesItAndLeavingThatPutsItBackAndTheFileIsAsItWas()
    {
        VehicleEditorViewModel editor = _builder.Build("SmallCar");
        VehicleStage stage = _builder.Stage;
        string before = _builder.ReadFile().ToJsonString();
        _builder.Main.Viewport.Scene.ShowChanges();
        LookFromTheSide();
        Vector3 pivot = _builder.Main.Viewport.Camera.Pivot;

        stage.KeyPressed(ViewportKey.T, ChordModifiers.None).Should().BeTrue();
        HashSet<ViewportKey> keys = new HashSet<ViewportKey>() { ViewportKey.W };
        ViewportInput input = new ViewportInput(ViewportButtons.None, false, keys, Vector2.Zero, 0);
        TimeSpan step = TimeSpan.FromSeconds(1.0 / 30);
        for (int i = 0; i < 100; i++)
        {
            stage.Advance(in input, 1f / 30);
            _builder.Main.Viewport.Scene.Game.Engine.Time.Advance(step);
            _builder.Main.Viewport.Scene.Game.RunFrame();
        }

        stage.IsDriving.Should().BeTrue();
        stage.Reading.Speed.Should().BeGreaterThan(15);
        _builder.Main.Viewport.Camera.Pivot.Z.Should().BeGreaterThan(pivot.Z + 4, "the view goes along");
        stage.KeyPressed(ViewportKey.Escape, ChordModifiers.None).Should().BeTrue("it ends the drive and not the creator");
        stage.IsDriving.Should().BeFalse();
        _builder.Main.Viewport.Camera.Pivot.Z.Should().BeApproximately(pivot.Z, 0.5f);
        _builder.ReadFile().ToJsonString().Should().Be(before);
        editor.IsUnsaved.Should().BeFalse();
    }

    [Fact]
    public void ATestDriveIsTimedByTheGamesClockHoweverSlowlyItIsDrawn()
    {
        _builder.Build("SmallCar");
        VehicleStage stage = _builder.Stage;
        _builder.Main.Viewport.Scene.ShowChanges();
        stage.Drive(true);
        HashSet<ViewportKey> keys = new HashSet<ViewportKey>() { ViewportKey.W };
        ViewportInput input = new ViewportInput(ViewportButtons.None, false, keys, Vector2.Zero, 0);
        TimeSpan step = TimeSpan.FromSeconds(1.0 / 15);
        for (int i = 0; i < 120; i++)
        {
            stage.Advance(in input, 2);
            _builder.Main.Viewport.Scene.Game.Engine.Time.Advance(step);
            _builder.Main.Viewport.Scene.Game.RunFrame();
        }

        stage.Reading.Seconds.Should().BeInRange(4.5f, 6.5f);
    }

    [Fact]
    public void ATestDriveHasItsOwnKeysAndTheBarReadsThem()
    {
        _builder.Build("SmallCar");
        VehicleStage stage = _builder.Stage;
        VehicleDriveViewModel bar = new VehicleDriveViewModel(stage);
        bar.Measured.Should().Be("W, A, S, D and Space");

        stage.Keys.Set(stage.Keys.Get(VehicleDriveKeys.Start)!, new KeyChord(ViewportKey.J));
        stage.Keys.Set(stage.Keys.Get(VehicleDriveKeys.Forward)!, new KeyChord(ViewportKey.I));

        bar.StartKey.Should().Be("J");
        bar.Tip.Should().Be("Test drive (J): I, A, S, D drive, Space is the hand brake, Esc puts it back");
        stage.KeyPressed(ViewportKey.T, ChordModifiers.None).Should().BeFalse();
        stage.KeyPressed(ViewportKey.J, ChordModifiers.None).Should().BeTrue();
        HashSet<ViewportKey> keys = new HashSet<ViewportKey>() { ViewportKey.I };
        ViewportInput input = new ViewportInput(ViewportButtons.None, false, keys, Vector2.Zero, 0);
        VehicleDriveKeys.Read(stage.Keys, VehicleDriveKeys.Forward, in input).Should().Be(1);
        VehicleDriveKeys.Read(stage.Keys, VehicleDriveKeys.Back, in input).Should().Be(0);
    }

    [Fact]
    public void ABoatIsNotDrivenOnTheGround()
    {
        _builder.Build("MotorBoat");

        _builder.Stage.CanDrive.Should().BeFalse();
        _builder.Stage.KeyPressed(ViewportKey.T, ChordModifiers.None).Should().BeFalse();
    }

    private void LookFromTheSide()
    {
        _builder.Main.Viewport.Camera.LookAt(new Vector3(0, 0.6f, 0), MathF.PI / 2, -0.5f, 8);
    }

    private Vector2 Find(Vector3 place)
    {
        return _builder.Main.Viewport.Camera.Project(place, Width, Height);
    }

    private void Drag(Vector3 from, Vector3 to)
    {
        VehicleStage stage = _builder.Stage;
        Vector2 start = Find(from);
        Vector2 end = Find(to);
        stage.PointerMoved(start, Width, Height);
        stage.PointerPressed(start, Width, Height);
        for (int i = 1; i <= 5; i++)
        {
            Vector2 at = Vector2.Lerp(start, end, i / 5f);
            stage.PointerMoved(at, Width, Height);
        }

        stage.PointerReleased();
    }
}
