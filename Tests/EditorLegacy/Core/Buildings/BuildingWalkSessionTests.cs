using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Buildings;
using FlickerVoid.EditorLegacy.Core.Meshes.Booleans;
using FlickerVoid.EngineLegacy.Buildings;
using FlickerVoid.EngineLegacy.Buildings.Plans;
using FlickerVoid.EngineLegacy.Creations;
using FlickerVoid.EngineLegacy.Interaction.Toggles;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EditorLegacy.Core.Tests.Buildings;

public sealed class BuildingWalkSessionTests : IDisposable
{
    private readonly BuildingWalkSessionTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void TheWalkerStartsOutsideTheFrontDoor()
    {
        BuildingFile building = BuildingFile.Create();

        Vector3 start = BuildingWalk.GetStart(building);

        start.X.Should().BeApproximately(0, 1e-3f);
        start.Z.Should().BeApproximately(-4.85f, 1e-3f, "two metres out from the front wall's middle");
    }

    [Fact]
    public void TheShotOutsideLooksAtTheWalkerAndTheBuilding()
    {
        BuildingFile building = BuildingFile.Create();
        BuildingWalk walk = _builder.Build(building);
        FlickerVoid.EngineLegacy.Rendering.Extraction.RenderCamera view = walk.View!.Value;
        FlickerVoid.EngineLegacy.Rendering.Cameras.CameraView drawn = FlickerVoid.EngineLegacy.Rendering.Cameras.CameraView.Create(view.Camera, view.Transform, 800, 600);

        Vector4 walker = Vector4.Transform(new Vector4(_builder.PlaceOf(walk), 1), drawn.ViewProjection);
        Vector4 middle = Vector4.Transform(new Vector4(0, 1, 0, 1), drawn.ViewProjection);

        bool[] seen = [IsSeen(walker), IsSeen(middle)];
        seen.Should().Equal(true, true);
    }

    [Fact]
    public void TheWalkersBodyStandsOnTheWalker()
    {
        BuildingWalk walk = _builder.Build(BuildingFile.Create());
        Vector3 walker = _builder.PlaceOf(walk);
        Vector3 body = Vector3.Zero;
        walk.World.Query(new QueryDescription().WithAll<EntityName, Transform>(), (ref EntityName name, ref Transform transform) =>
        {
            if (name.Value == "Walker Look")
            {
                body = transform.Position;
            }
        });

        Vector2 apart = new(body.X - walker.X, body.Z - walker.Z);
        apart.Length().Should().BeLessThan(0.01f);
        body.Y.Should().BeApproximately(walker.Y + 0.85f, 0.05f);
    }

    private static bool IsSeen(Vector4 clip)
    {
        Vector3 device = new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
        return MathF.Abs(device.X) <= 1 && MathF.Abs(device.Y) <= 1 && device.Z >= 0 && device.Z <= 1;
    }

    [Fact]
    public void AClickOnTheDoorWalksToItAndOpensItAndOnceInsideClicksPassThroughTheRoof()
    {
        Assert.SkipUnless(SolidBoolean.IsAvailable, "The Booleans' native library is not here.");
        BuildingFile building = BuildingFile.Create();
        BuildingTools.Rebuild(building);
        BuildingWalk walk = _builder.Build(building);
        Entity door = walk.Game.Services.GetService<CreationParts>()!.Find(walk.Building, "storey.0.door.9");

        walk.Click(BuildingWalkSessionTestsBuilder.Toward(new Vector3(0, 1.2f, -2.85f), new Vector3(0, 6, -12)));
        walk.Run(3);
        bool open = walk.World.Get<Toggle>(door).Open;
        walk.Click(BuildingWalkSessionTestsBuilder.Toward(new Vector3(0, 0.2f, -1.5f), new Vector3(0, 1.5f, -8)));
        walk.Run(4);
        walk.Click(BuildingWalkSessionTestsBuilder.Down(new Vector3(1.5f, 0.2f, 1)));
        walk.Run(6);

        open.Should().BeTrue("the walker reached the door and used it");
        Vector3 reached = _builder.PlaceOf(walk);
        reached.X.Should().BeApproximately(1.5f, 0.3f);
        reached.Z.Should().BeApproximately(1, 0.3f);
    }

    [Fact]
    public void AClickOnThePlatformWalksOntoItAndRidesItUpEvenFromAStopOverTheShaft()
    {
        Assert.SkipUnless(SolidBoolean.IsAvailable, "The Booleans' native library is not here.");
        BuildingFile building = BuildingFile.Create();
        building.Storeys[0].Openings[0].Kind = OpeningKind.Doorway;
        BuildingTools.SetStoreys(building, 3, false);
        Vector2 shaft = BuildingTools.GetElevatorPlace(building);
        BuildingTools.AddElevator(building, shaft, 270);
        BuildingTools.Rebuild(building);
        BuildingWalk walk = _builder.Build(building);
        Vector3 platform = new(shaft.X, 0, shaft.Y);
        float first = building.GetFloorHeight(1);
        float second = building.GetFloorHeight(2);

        walk.Click(BuildingWalkSessionTestsBuilder.Down(new Vector3(0, 0.2f, -1)));
        walk.Run(6);
        walk.Click(BuildingWalkSessionTestsBuilder.Down(platform));
        walk.Run(8);
        float ridden = _builder.PlaceOf(walk).Y;
        walk.Click(BuildingWalkSessionTestsBuilder.Down(new Vector3(0, first, 0)));
        walk.Run(5);
        walk.Click(BuildingWalkSessionTestsBuilder.Down(platform));
        walk.Run(8);

        ridden.Should().BeApproximately(first, 0.15f, "the walker stepped onto the platform at the ground floor and rode it up");
        _builder.PlaceOf(walk).Y.Should().BeApproximately(second, 0.15f, "on the first floor the platform stands in the shaft, off the paths, and is still boarded");
    }

    [Fact]
    public void TheHallsShotGoesLiveWhenTheWalkerEntersTheHall()
    {
        Assert.SkipUnless(SolidBoolean.IsAvailable, "The Booleans' native library is not here.");
        BuildingFile building = BuildingFile.Create();
        building.Storeys[0].Openings[0].Kind = OpeningKind.Doorway;
        int id = BuildingTools.AddShot(building, 0, new Vector3(0, 10, -10), Quaternion.Identity);
        building.Shots[0].Name = "Hall shot";
        building.Shots[0].Triggers.Add(new ShotTrigger { Target = TriggerTarget.Room, Level = 0, Room = "Hall" });
        BuildingTools.Rebuild(building);
        BuildingWalk walk = _builder.Build(building);
        string before = walk.LiveShot;

        walk.Click(BuildingWalkSessionTestsBuilder.Down(new Vector3(0, 0.2f, 0)));
        walk.Run(6);

        id.Should().Be(1);
        before.Should().Be("Walk Outside");
        walk.LiveShot.Should().NotBe("Walk Outside", "the hall's trigger switched to its shot");
        walk.View.Should().NotBeNull();
    }
}
