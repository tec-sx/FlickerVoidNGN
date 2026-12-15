using System;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction.Cameras;

namespace Straylight.Framework.Presentation.Direction.Tests.Cameras;

public sealed class CameraRailTableTests : IDisposable
{
    private const string Yard = """
        {
          "entities": [
            { "id": "00000000000000a1", "name": "Keeper", "transform": { "position": [4, 0, 0] } },
            { "id": "00000000000000b1", "name": "Dolly Track", "transform": { "position": [0, 3, -5] },
              "rail": { "points": [[0, 0, 0], [10, 0, 0]] } },
            { "id": "00000000000000b2", "name": "Ring", "transform": { "position": [0, 0, 0] }, "rail": { "points": [[0, 0, 0], [10, 0, 0], [10, 0, 10], [0, 0, 10]], "closed": true } },
            { "id": "00000000000000c1", "name": "Dolly", "transform": { "position": [0, 0, 0] }, "cameraRail": { "rail": "00000000000000b1", "target": "00000000000000a1", "lookOffset": [0, 1, 0] } },
            { "id": "00000000000000c3", "name": "Slider", "transform": { "position": [0, 0, 0] }, "cameraRail": { "rail": "00000000000000b1", "distance": 5 } },
            { "id": "00000000000000c2", "name": "Orbit", "transform": { "position": [0, 0, 0] }, "cameraRail": { "rail": "00000000000000b2", "distance": 1, "settle": 1 } }
          ]
        }
        """;

    private readonly DirectionManagerTestsBuilder _builder = new DirectionManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ScenesGiveRidersAndWriteThemBack()
    {
        _builder.WithScene(Yard).Build();

        _builder.Write(_builder.Find("00000000000000c1"), "cameraRail").Should().Be("{\"rail\":\"00000000000000b1\",\"target\":\"00000000000000a1\",\"lookOffset\":[0,1,0]}");
        _builder.Write(_builder.Find("00000000000000c2"), "cameraRail").Should().Be("{\"rail\":\"00000000000000b2\",\"distance\":1,\"settle\":1}");
    }

    [Fact]
    public void ARiderWithATargetStaysOnTheRailNearestItAndLooksAtIt()
    {
        _builder.WithScene(Yard).Build();
        Entity dolly = _builder.Find("00000000000000c1");

        _builder.Run();

        Vector3 place = _builder.Game.Transforms.GetWorldPosition(dolly);
        Vector3.Distance(place, new Vector3(4, 3, -5)).Should().BeLessThan(1e-3f);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, _builder.Game.Transforms.GetWorldRotation(dolly));
        Vector3 toward = Vector3.Normalize(new Vector3(4, 1, 0) - place);
        Vector3.Distance(forward, toward).Should().BeLessThan(1e-3f);
    }

    [Fact]
    public void ARiderCanLeadItsTargetAlongTheRail()
    {
        _builder.WithScene(Yard).Build();
        Entity dolly = _builder.Find("00000000000000c1");
        CameraRailTable riders = _builder.Direction.CameraRails;

        riders.SetAhead(dolly, 2);
        _builder.Run();

        riders.GetShownDistance(dolly).Should().BeApproximately(6, 1e-3f);
    }

    [Fact]
    public void ARiderDrivenByDistanceEasesThereAndTheShortWayRoundAClosedRail()
    {
        _builder.WithScene(Yard).Build();
        Entity orbit = _builder.Find("00000000000000c2");
        CameraRailTable riders = _builder.Direction.CameraRails;

        _builder.Run();
        riders.GetShownDistance(orbit).Should().Be(1);
        riders.SetDistance(orbit, 37);
        _builder.Run();
        float easing = riders.GetShownDistance(orbit);
        _builder.Run(2);

        (easing < 1 || easing > 37).Should().BeTrue("from 1 to 37 on a ring of 40 is four metres back through 0, not 36 on");
        riders.GetShownDistance(orbit).Should().BeApproximately(37, 0.05f);
    }

    [Fact]
    public void ARiderWithoutATargetLooksAlongTheRail()
    {
        _builder.WithScene(Yard).Build();
        Entity slider = _builder.Find("00000000000000c3");

        _builder.Run();

        Vector3.Distance(_builder.Game.Transforms.GetWorldPosition(slider), new Vector3(5, 3, -5)).Should().BeLessThan(1e-3f);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, _builder.Game.Transforms.GetWorldRotation(slider));
        Vector3.Distance(forward, Vector3.UnitX).Should().BeLessThan(1e-3f);
    }

    [Fact]
    public void ADistanceSetIsSavedAndLaidBack()
    {
        _builder.WithScene(Yard).Build();
        _builder.Direction.CameraRails.SetDistance(_builder.Find("00000000000000c2"), 12);

        _builder.Save();
        _builder.Direction.CameraRails.SetDistance(_builder.Find("00000000000000c2"), 30);
        _builder.Load();

        _builder.Direction.CameraRails.GetDistance(_builder.Find("00000000000000c2")).Should().Be(12);
    }
}
