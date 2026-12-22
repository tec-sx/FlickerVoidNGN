using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction.Cameras;

namespace Straylight.Framework.Presentation.Direction.Tests.Cameras;

public sealed class CameraTableTests : IDisposable
{
    private const string Yard = """
        {
          "entities": [
            { "id": "00000000000000c1", "name": "Main Camera", "transform": { "position": [0, 2, 0] },
              "camera": { "fieldOfView": 40, "lens": "Cameras/Main.sllens" } },
            { "id": "00000000000000c2", "name": "Map Camera", "transform": { "position": [0, 0, 0] }, "camera": { "projection": "orthographic", "height": 12, "far": 80 } },
            { "id": "00000000000000c3", "name": "Broken", "transform": { "position": [0, 0, 0] }, "camera": { "projection": "fisheye" } }
          ]
        }
        """;

    private readonly DirectionManagerTestsBuilder _builder = new DirectionManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ScenesGiveCamerasWithTheirDefaultsAndWriteBackOnlyWhatDiffers()
    {
        _builder.WithScene(Yard).Build();
        CameraTable cameras = _builder.Direction.Cameras;
        Entity main = _builder.Find("00000000000000c1");
        Entity map = _builder.Find("00000000000000c2");

        CameraProjection projection = cameras.GetProjection(main);
        projection.Kind.Should().Be(ProjectionKind.Perspective);
        projection.FieldOfView.Should().Be(40);
        projection.NearPlane.Should().Be(0.1f);
        projection.FarPlane.Should().Be(200);
        cameras.GetLens(main).Should().Be("Cameras/Main.sllens");
        cameras.GetProjection(map).OrthographicHeight.Should().Be(12);
        _builder.Write(main, "camera").Should().Be("{\"fieldOfView\":40,\"lens\":\"Cameras/Main.sllens\"}");
        _builder.Write(map, "camera").Should().Be("{\"projection\":\"orthographic\",\"height\":12,\"far\":80}");
        _builder.LogText().Should().Contain("Broken").And.Contain("none of perspective, orthographic", _builder.LogText());
        cameras.Count.Should().Be(3, "a camera with a wrong projection is still a camera, with the default one");
    }

    [Fact]
    public void TheShownPoseIsWhereTheEntityIsInTheWorldKeptInsideItsLimits()
    {
        _builder.Build();
        CameraTable cameras = _builder.Direction.Cameras;
        Entity rig = _builder.AddEntity(new Vector3(5, 0, 0));
        Entity camera = _builder.AddEntity(new Vector3(0, 2, 0));
        _builder.Game.Transforms.SetParent(camera, rig);
        CameraDescription description = CameraDescription.CreateDefault();
        cameras.Add(camera, in description);
        Entity boxed = _builder.AddEntity(new Vector3(5, 2, 0));
        description.HasLimits = true;
        description.LimitMin = new Vector3(-3, 0, -3);
        description.LimitMax = new Vector3(3, 10, 3);
        cameras.Add(boxed, in description);

        _builder.Run();

        cameras.GetShownPosition(camera).Should().Be(new Vector3(5, 2, 0));
        cameras.GetShownPosition(boxed).Should().Be(new Vector3(3, 2, 0));
        CameraSetup setup = cameras.GetSetup(camera);
        setup.Position.Should().Be(new Vector3(5, 2, 0));
    }

    [Fact]
    public void AShakeMovesTheShownPoseButNotTheEntityAndDiesAwayOverItsSeconds()
    {
        _builder.Build();
        CameraTable cameras = _builder.Direction.Cameras;
        Entity camera = _builder.AddEntity(new Vector3(0, 2, 0));
        CameraDescription description = CameraDescription.CreateDefault();
        cameras.Add(camera, in description);

        cameras.Shake(camera, 1, 0.5f);
        float furthest = 0;
        for (int i = 0; i < 10; i++)
        {
            _builder.Run();
            float away = Vector3.Distance(cameras.GetShownPosition(camera), new Vector3(0, 2, 0));
            furthest = MathF.Max(furthest, away);
        }

        furthest.Should().BeGreaterThan(0.01f);
        furthest.Should().BeLessThanOrEqualTo(description.ShakePosition * 1.42f, "across and up, each at most the shake's metres");
        _builder.Game.Transforms.GetWorldPosition(camera).Should().Be(new Vector3(0, 2, 0));
        _builder.Run(0.4f);
        cameras.GetShake(camera).Should().Be(0);
        cameras.GetShownPosition(camera).Should().Be(new Vector3(0, 2, 0));
        cameras.GetShownRotation(camera).Should().Be(Quaternion.Identity);
    }

    [Fact]
    public void AStrongerShakeTakesOverAndAWeakerOneLeavesTheShakeAsItIs()
    {
        _builder.Build();
        CameraTable cameras = _builder.Direction.Cameras;
        Entity camera = _builder.AddEntity(Vector3.Zero);
        CameraDescription description = CameraDescription.CreateDefault();
        description.ShakeFalloff = 1;
        cameras.Add(camera, in description);

        cameras.Shake(camera, 0.5f, 1);
        _builder.Run(0.2f);
        cameras.GetShake(camera).Should().BeApproximately(0.4f, 1e-3f, "a falloff of 1 fades it evenly");
        cameras.Shake(camera, 0.2f, 1);
        cameras.GetShake(camera).Should().BeApproximately(0.4f, 1e-3f);
        cameras.Shake(camera, 0.9f, 1);
        cameras.GetShake(camera).Should().BeApproximately(0.9f, 1e-3f);
    }

    [Fact]
    public void ACameraThatAlwaysShakesKeepsItsConstantShake()
    {
        _builder.Build();
        CameraTable cameras = _builder.Direction.Cameras;
        Entity camera = _builder.AddEntity(Vector3.Zero);
        CameraDescription description = CameraDescription.CreateDefault();
        description.ShakeConstant = 0.3f;
        cameras.Add(camera, in description);

        _builder.Run(1);

        cameras.GetShake(camera).Should().BeApproximately(0.3f, 1e-5f, "as a hand-held camera");
        cameras.GetShownPosition(camera).Should().NotBe(Vector3.Zero);
    }

    [Fact]
    public void ZoomNarrowsTheFieldOfViewAndTheHeightShown()
    {
        _builder.WithScene(Yard).Build();
        CameraTable cameras = _builder.Direction.Cameras;
        Entity main = _builder.Find("00000000000000c1");
        Entity map = _builder.Find("00000000000000c2");

        cameras.SetZoom(main, 2);
        cameras.SetZoom(map, 2);
        _builder.Run();

        float expected = 2 * MathF.Atan(MathF.Tan(20 * MathF.PI / 180) / 2) * 180 / MathF.PI;
        cameras.GetShownProjection(main).FieldOfView.Should().BeApproximately(expected, 1e-3f);
        cameras.GetShownProjection(map).OrthographicHeight.Should().BeApproximately(6, 1e-5f);
        cameras.GetProjection(main).FieldOfView.Should().Be(40, "the camera's own lens is kept");
    }

    [Fact]
    public void APunchZoomsInOverItsAttackAndBackOverItsRelease()
    {
        _builder.WithScene(Yard).Build();
        CameraTable cameras = _builder.Direction.Cameras;
        Entity main = _builder.Find("00000000000000c1");

        cameras.Punch(main, 0.25f);
        _builder.Run(0.06f);
        float tight = cameras.GetShownProjection(main).FieldOfView;
        _builder.Run(0.36f);
        float back = cameras.GetShownProjection(main).FieldOfView;

        float expected = 2 * MathF.Atan(MathF.Tan(20 * MathF.PI / 180) / 1.25f) * 180 / MathF.PI;
        tight.Should().BeApproximately(expected, 0.05f, "at the top of its attack it is in by its amount");
        back.Should().Be(40);
    }

    [Fact]
    public void AZoomSetIsSavedAndLaidBack()
    {
        _builder.WithScene(Yard).Build();
        CameraTable cameras = _builder.Direction.Cameras;
        cameras.SetZoom(_builder.Find("00000000000000c1"), 1.5f);

        _builder.Save();
        cameras.SetZoom(_builder.Find("00000000000000c1"), 3);
        _builder.Load();

        cameras.GetZoom(_builder.Find("00000000000000c1")).Should().Be(1.5f);
        cameras.GetZoom(_builder.Find("00000000000000c2")).Should().Be(1);
    }

    [Theory]
    [InlineData(float.NaN, 2)]
    [InlineData(float.PositiveInfinity, 2)]
    [InlineData(0, CameraTable.LeastZoom)]
    [InlineData(1e30f, CameraTable.MostZoom)]
    public void AZoomIsHeldInItsRangeAndOneThatIsNoNumberChangesNothing(float zoom, float expected)
    {
        _builder.Build();
        CameraTable cameras = _builder.Direction.Cameras;
        Entity camera = _builder.AddEntity(Vector3.Zero);
        CameraDescription description = CameraDescription.CreateDefault();
        cameras.Add(camera, in description);
        cameras.SetZoom(camera, 2);

        cameras.SetZoom(camera, zoom);
        _builder.Run();

        cameras.GetZoom(camera).Should().Be(expected);
        cameras.GetSetup(camera).IsWhole.Should().BeTrue();
    }

    [Fact]
    public void AShakeMovesInEveryFrameAfterADay()
    {
        _builder.Build();
        CameraTable cameras = _builder.Direction.Cameras;
        Entity camera = _builder.AddEntity(Vector3.Zero);
        CameraDescription description = CameraDescription.CreateDefault();
        description.ShakeConstant = 0.5f;
        cameras.Add(camera, in description);
        cameras.Update(86400);
        Vector3 last = cameras.GetShownPosition(camera);

        for (int i = 0; i < 100; i++)
        {
            cameras.Update(1f / 120);
            Vector3 now = cameras.GetShownPosition(camera);
            now.Should().NotBe(last);
            last = now;
        }
    }
}
