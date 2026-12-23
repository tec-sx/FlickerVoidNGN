using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Vehicles;
using Straylight.Editor.Vehicles;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Tests.Vehicles;

[Collection(GameCollection.Name)]
public sealed class VehicleEditorViewModelTests : IDisposable
{
    private readonly VehicleEditorViewModelTestsBuilder _builder = new VehicleEditorViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void OpeningAVehicleShowsItsPanelAndListsItsAxlesMassSeatsAndParts()
    {
        VehicleEditorViewModel editor = _builder.Build("SmallCar");

        _builder.Main.ShowsCreation.Should().BeTrue();
        _builder.Main.OutlinerTab.Should().Be(MainWindowViewModel.PartsTab);
        _builder.Main.PartsTitle.Should().Be("Mine");
        editor.Problems.Should().BeEmpty();
        editor.Parts.Should().Contain(part => part.Id == "axle.0");
        editor.Parts.Should().Contain(part => part.Id == VehicleHandle.MassId);
        editor.Parts.Should().HaveCountGreaterThan(8);
        editor.IsUnsaved.Should().BeFalse("opening changes nothing");
    }

    [Fact]
    public void EveryRowIsOneUndoStepAndInTheFileAtOnce()
    {
        VehicleEditorViewModel editor = _builder.Build("SmallCar");
        string before = _builder.ReadFile().ToJsonString();
        double wheelbase = editor.Wheelbase;

        editor.Wheelbase = 3.2;
        editor.WheelSize = 80;
        editor.Torque = 900;

        VehicleFile file = _builder.ReadVehicle();
        file.Wheels.Radius.Should().BeApproximately(0.4f, 1e-3f);
        file.Drive.Torque.Should().Be(900);
        editor.IsUnsaved.Should().BeTrue();
        _builder.Undo();
        _builder.Undo();
        _builder.Undo();
        editor.Wheelbase.Should().Be(wheelbase);
        _builder.ReadFile().ToJsonString().Should().Be(before);
        editor.IsUnsaved.Should().BeFalse();
    }

    [Fact]
    public void AnotherColourIsInTheVehiclesOwnMaterialsAndGoesInOneUndoStep()
    {
        VehicleEditorViewModel editor = _builder.Build("SmallCar");
        Vector3 before = editor.Colors[0].Color;

        editor.Colors[0].B = 0.7;

        VehicleFile file = _builder.ReadVehicle();
        string painted = file.Materials[file.FindMaterial("paint")].File;
        painted.Should().Be("Vehicles/Mine Paint.slmat");
        JsonObject material = _builder.ReadFile(painted);
        material["parent"]!.GetValue<string>().Should().StartWith("Extensions/Vehicles/Materials/");
        material["parameters"]!["tint"]![2]!.GetValue<double>().Should().BeApproximately(0.7, 1e-3);
        file.Materials[file.FindMaterial("paint")].Dented.Should().Be("Vehicles/Mine Paint Dented.slmat");
        editor.Problems.Should().BeEmpty("the new material is found before it is saved");
        _builder.Undo();
        editor.Colors[0].Color.Should().Be(before);
        editor.IsUnsaved.Should().BeFalse();
    }

    [Fact]
    public void AFasterOnePullsAsBefore()
    {
        VehicleEditorViewModel editor = _builder.Build("SmallCar");
        float pull = VehicleFigures.GetPull(editor.File, 5);

        editor.TopSpeed *= 1.5;

        VehicleFigures.GetPull(editor.File, 5).Should().BeApproximately(pull, pull * 0.25f);
    }

    [Fact]
    public void AnotherPresetStartsAgainAndOneUndoBringsTheOldBack()
    {
        VehicleEditorViewModel editor = _builder.Build("SmallCar");
        editor.Mass = 1500;

        editor.Presets[4].ChooseCommand.Execute(null);
        bool isBoat = editor.IsBoat;
        _builder.Undo();

        isBoat.Should().BeTrue();
        editor.IsBoat.Should().BeFalse();
        editor.Mass.Should().Be(1500);
    }

    [Fact]
    public void AMassTooHighIsToldBesideItAndNotAmongTheFilesProblems()
    {
        VehicleEditorViewModel editor = _builder.Build("Van");
        editor.Choose(VehicleHandle.MassId);

        editor.MassHeight = 2.5;

        editor.BalanceProblems.Should().NotBeEmpty();
        editor.Problems.Should().BeEmpty();
        editor.IsMassChosen.Should().BeTrue("what is chosen stays so through an edit");
    }

    [Fact]
    public void AnAxleIsAddedBehindTheLastAndTakenOut()
    {
        VehicleEditorViewModel editor = _builder.Build("Truck");
        int axles = editor.File.Wheels.Axles.Length;

        editor.AddAxleCommand.Execute(null);

        editor.File.Wheels.Axles.Should().HaveCount(axles + 1);
        editor.IsAxleChosen.Should().BeTrue();
        editor.RemoveCommand.Execute(null);
        editor.File.Wheels.Axles.Should().HaveCount(axles);
        editor.HasChosen.Should().BeFalse();
    }

    [Fact]
    public void LeavingTheCreatorShowsTheSceneAgain()
    {
        _builder.Build("SmallCar");

        _builder.Main.Viewport.LeaveCreator();

        _builder.Main.Creation.Should().BeNull();
        _builder.Main.ShowsCreation.Should().BeFalse();
        _builder.Main.OutlinerTab.Should().Be(MainWindowViewModel.SceneTab);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void EveryPresetStartsWithoutAProblem(int preset)
    {
        VehicleEditorViewModel editor = _builder.Build("SmallCar");

        editor.Start(preset);

        editor.Problems.Should().BeEmpty();
        editor.BalanceProblems.Should().BeEmpty();
        editor.PullProblems.Should().BeEmpty();
        editor.SeatProblems.Should().BeEmpty();
        editor.Colors.Should().NotBeEmpty();
    }
}
