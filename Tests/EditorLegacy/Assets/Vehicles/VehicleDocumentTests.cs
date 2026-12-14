using FlickerVoid.EditorLegacy.Assets.Vehicles;
using FlickerVoid.EditorLegacy.Core.Undo;
using FlickerVoid.EditorLegacy.Core.Meshes.Doors;
using FlickerVoid.EngineLegacy.Runtime.Solids;
using FlickerVoid.EngineLegacy.Vehicles;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Vehicles;

public sealed class VehicleDocumentTests : IDisposable
{
    private readonly VehicleDocumentTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void HoldsAnEditUnsavedWhereEveryLoadSeesIt()
    {
        VehicleDocument document = _builder.Build();

        document.SetWheelCount(6);

        _builder.Content.IsUnsaved(VehicleDocumentTestsBuilder.Van).Should().BeTrue();
        _builder.Load().Wheels.Should().HaveCount(6, "placed copies load what is held");
        _builder.ReadDisk().Wheels.Should().HaveCount(4, "nothing is saved yet");
    }

    [Fact]
    public void ReportsTheFileChangedAsHotReloadDoes()
    {
        VehicleDocument document = _builder.Build();
        List<string> changed = [];
        _builder.Content.Changed += changed.Add;

        document.SetType(VehicleType.Motorcycle);

        string fullPath = _builder.Content.GetFullPath(VehicleDocumentTestsBuilder.Van);
        changed.Should().Equal(fullPath);
    }

    [Fact]
    public void UndoesEachEditAsOneStep()
    {
        VehicleDocument document = _builder.Build();
        UndoHistory history = _builder.Content.GetHistory(VehicleDocumentTestsBuilder.Van);

        document.SetWheelCount(8);
        document.SetType(VehicleType.Motorcycle);
        history.Undo();

        VehicleFile undone = _builder.Load();
        undone.Type.Should().Be(VehicleType.Car);
        undone.Wheels.Should().HaveCount(8);
        history.Undo();
        _builder.Load().Wheels.Should().HaveCount(4);
        _builder.Content.IsUnsaved(VehicleDocumentTestsBuilder.Van).Should().BeFalse("undoing every edit gives back the file on disk");
    }

    [Fact]
    public void ANewSolidForAPartIsOneUndoStepThatPlacedCopiesSee()
    {
        VehicleDocument document = _builder.Build();
        UndoHistory history = _builder.Content.GetHistory(VehicleDocumentTestsBuilder.Van);
        SolidMesh taller = SolidMesh.Box(new System.Numerics.Vector3(1, 3, 1));

        document.SetMesh("body", taller);

        _builder.Load().Body.Mesh.Points.Max(point => point.Y).Should().Be(3);
        history.Undo();
        _builder.Load().Body.Mesh.Points.Max(point => point.Y).Should().NotBe(3);
    }

    [Fact]
    public void TheMirrorSwitchIsOneUndoStepHeldInTheFile()
    {
        VehicleDocument document = _builder.Build();
        UndoHistory history = _builder.Content.GetHistory(VehicleDocumentTestsBuilder.Van);

        document.SetMirror("body", true);

        _builder.Load().Body.Mirror.Should().BeTrue();
        history.Undo();
        _builder.Load().Body.Mirror.Should().BeFalse();
        Action unknown = () => document.SetMirror("roof", true);
        unknown.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void APlacedDoorIsOneUndoStepThatPlacedCopiesSee()
    {
        Assert.SkipUnless(FlickerVoid.EditorLegacy.Core.Meshes.Doors.DoorFitter.IsAvailable, "Manifold's library is not built.");
        VehicleDocument document = _builder.Build();
        UndoHistory history = _builder.Content.GetHistory(VehicleDocumentTestsBuilder.Van);
        SolidMesh body = document.Vehicle.Body.Mesh;
        float side = body.Points.Max(point => point.X);
        float floor = body.Points.Min(point => point.Y);
        EngineLegacy.Creations.DoorFit fit = new() { Wall = "body", Centre = new System.Numerics.Vector3(side, floor + 0.1f, 0), Normal = System.Numerics.Vector3.UnitX, Right = -System.Numerics.Vector3.UnitZ, Width = 0.4f, Height = 0.4f };

        string? id = document.PlaceDoor(fit);

        id.Should().Be("door.1");
        _builder.Load().Doors.Should().ContainSingle();
        _builder.Load().Doors[0].Fit.Should().NotBeNull();
        _builder.Load().Body.Source.Should().NotBeNull();
        history.Undo();
        _builder.Load().Doors.Should().BeEmpty();
        _builder.Load().Body.Source.Should().BeNull();
        document.IsDoorWall("roof").Should().BeFalse("it is not a part of the vehicle");
    }

    [Fact]
    public void ASolidForAPartTheVehicleLacksIsRefused()
    {
        VehicleDocument document = _builder.Build();

        Action set = () => document.SetMesh("roof", SolidMesh.Box(System.Numerics.Vector3.One));

        set.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void KeepsTheSchemaTheFileNames()
    {
        VehicleDocument document = _builder.Build();

        document.SetWheelCount(6);
        _builder.Content.Save(VehicleDocumentTestsBuilder.Van);

        _builder.ReadDisk().Schema.Should().Be(".schemas/vehicle.schema.json");
    }
}
