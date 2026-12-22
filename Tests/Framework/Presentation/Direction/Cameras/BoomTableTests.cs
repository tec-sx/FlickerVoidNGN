using System;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction.Cameras;

namespace Straylight.Framework.Presentation.Direction.Tests.Cameras;

public sealed class BoomTableTests : IDisposable
{
    private const string Yard = """
        {
          "entities": [
            { "id": "00000000000000a1", "name": "Keeper", "transform": { "position": [0, 0, 0] } },
            { "id": "00000000000000c1", "name": "Camera", "parent": "00000000000000a1", "transform": { "position": [0, 1.5, 0] },
              "camera": {}, "boom": { "length": 4, "pitch": 30, "turnSettle": 0.2 } }
          ]
        }
        """;

    private readonly DirectionManagerTestsBuilder _builder = new DirectionManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ScenesGiveBoomsAndWriteThemBack()
    {
        _builder.WithScene(Yard).Build();
        Entity camera = _builder.Find("00000000000000c1");

        _builder.Write(camera, "boom").Should().Be("{\"pitch\":30,\"turnSettle\":0.2}");
    }

    [Fact]
    public void TheArmHoldsTheCameraBehindAndAboveItsEntityLookingAtItAndNeverMovesTheEntity()
    {
        _builder.WithScene(Yard).Build();
        Entity camera = _builder.Find("00000000000000c1");

        _builder.Run();

        Vector3 place = _builder.Direction.Cameras.GetShownPosition(camera);
        Vector3.Distance(place, new Vector3(0, 3.5f, 4 * MathF.Cos(MathF.PI / 6))).Should().BeLessThan(1e-4f);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, _builder.Direction.Cameras.GetShownRotation(camera));
        Vector3 toward = Vector3.Normalize(new Vector3(0, 1.5f, 0) - place);
        Vector3.Distance(forward, toward).Should().BeLessThan(1e-4f);
        _builder.Game.Transforms.GetWorldPosition(camera).Should().Be(new Vector3(0, 1.5f, 0), "the entity is the arm's origin");
    }

    [Fact]
    public void TheEntitysTurnTurnsTheArmAndTheCamerasOwnTurnComesAfter()
    {
        _builder.Build();
        Quaternion east = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        Entity camera = _builder.AddEntity(Vector3.Zero, east);
        CameraDescription lens = CameraDescription.Of(Straylight.Engine.Managers.Graphics.Cameras.CameraProjection.Perspective(50, 0.1f, 100));
        _builder.Direction.Cameras.Add(camera, in lens);
        BoomDescription description = BoomDescription.Of();
        description.CameraRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        _builder.Direction.Booms.Add(camera, in description);

        _builder.Run();

        Vector3.Distance(_builder.Direction.Cameras.GetShownPosition(camera), new Vector3(4, 0, 0)).Should().BeLessThan(1e-4f, "the entity's +z faces +x");
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, _builder.Direction.Cameras.GetShownRotation(camera));
        Vector3.Distance(forward, new Vector3(0, 0, 1)).Should().BeLessThan(1e-4f, "turned a quarter more on its own, it looks along +z");
    }

    [Fact]
    public void WhileEditedTheArmStillPlacesTheCameraAtOnceSoTheEditorShowsWhereItLooksFrom()
    {
        _builder.WithScene(Yard).Editing().Build();
        Entity camera = _builder.Find("00000000000000c1");

        _builder.Run();

        Vector3 place = _builder.Direction.Cameras.GetShownPosition(camera);
        Vector3.Distance(place, new Vector3(0, 3.5f, 4 * MathF.Cos(MathF.PI / 6))).Should().BeLessThan(1e-4f);
    }

    [Fact]
    public void AWallPullsTheArmInAtOnceAndItEasesBackOutOnceTheWallIsGone()
    {
        _builder.WithScene(Yard).Build();
        Entity camera = _builder.Find("00000000000000c1");
        Entity wall = _builder.AddWall(new Vector3(0, 2, 2.5f), new Vector3(3, 3, 0.25f));
        BoomTable booms = _builder.Direction.Booms;

        _builder.Run();
        float blocked = booms.GetShownLength(camera);
        _builder.Game.Physics.RemoveBody(wall);
        _builder.Run();
        float easing = booms.GetShownLength(camera);
        _builder.Run(2);

        blocked.Should().BeLessThan(2.5f, "the ball of the camera's radius stops at the wall");
        easing.Should().BeGreaterThan(blocked).And.BeLessThan(4);
        booms.GetShownLength(camera).Should().BeApproximately(4, 1e-3f);
    }

    [Fact]
    public void ATurnIsHeldInsideThePitchLimitsAndEasedByTheTurnSettle()
    {
        _builder.WithScene(Yard).Build();
        Entity camera = _builder.Find("00000000000000c1");
        BoomTable booms = _builder.Direction.Booms;

        _builder.Run();
        booms.SetTurn(camera, 90, 120);
        booms.Turn(camera, 10, 0);
        _builder.Run();
        float easing = booms.GetShownYaw(camera);
        _builder.Run(1);

        booms.GetYaw(camera).Should().Be(100);
        booms.GetPitch(camera).Should().Be(80);
        easing.Should().BeGreaterThan(0).And.BeLessThan(100);
        booms.GetShownYaw(camera).Should().BeApproximately(100, 1e-2f);
    }

    [Fact]
    public void ATurnIsSavedAndLaidBack()
    {
        _builder.WithScene(Yard).Build();
        BoomTable booms = _builder.Direction.Booms;
        booms.SetTurn(_builder.Find("00000000000000c1"), 45, 10);
        booms.SetLength(_builder.Find("00000000000000c1"), 6);

        _builder.Save();
        booms.SetTurn(_builder.Find("00000000000000c1"), 0, 0);
        _builder.Load();

        Entity camera = _builder.Find("00000000000000c1");
        booms.GetYaw(camera).Should().Be(45);
        booms.GetPitch(camera).Should().Be(10);
        booms.GetLength(camera).Should().Be(6);
    }

    [Fact]
    public void ATurnOrALengthThatIsNoNumberChangesNothing()
    {
        _builder.WithScene(Yard).Build();
        Entity camera = _builder.Find("00000000000000c1");
        BoomTable booms = _builder.Direction.Booms;

        booms.SetTurn(camera, float.NaN, 10);
        booms.SetTurn(camera, 10, float.NaN);
        booms.SetLength(camera, float.PositiveInfinity);

        booms.GetYaw(camera).Should().Be(0);
        booms.GetPitch(camera).Should().Be(30);
        booms.GetLength(camera).Should().Be(4);
    }
}
