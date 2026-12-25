using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Direction;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Input.Tests;

public sealed class PointerTests : IDisposable
{
    // Two cameras 10 m over the ground looking straight down, screen up toward -Z: one seeing 10 m from bottom to top, one 90 degrees.
    private const string Scene = """
        {
          "entities": [
            { "id": "00000000000000c1", "name": "Above", "transform": { "position": [0, 10, 0], "rotation": [-0.70710677, 0, 0, 0.70710677] },
              "camera": { "projection": "orthographic", "height": 10, "near": 0.1, "far": 50 } },
            { "id": "00000000000000c2", "name": "Wide", "transform": { "position": [0, 10, 0], "rotation": [-0.70710677, 0, 0, 0.70710677] },
              "camera": { "projection": "perspective", "fieldOfView": 90, "near": 0.1, "far": 50 } },
            { "id": "0000000000000001", "name": "Ground", "transform": { "position": [0, -0.5, 0] }, "rigidBody": { "shape": { "box": [20, 0.5, 20] } } },
            { "id": "0000000000000002", "name": "Crate", "transform": { "position": [2.5, 0.5, 0] }, "rigidBody": { "shape": { "box": [0.5, 0.5, 0.5] } } }
          ]
        }
        """;

    private readonly ActionManagerTestsBuilder _builder = new ActionManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AnOrthographicCamerasRayGoesStraightOnFromThePointersPlace()
    {
        Build("00000000000000c1");

        _builder.Point(75, 50);
        _builder.Frame();
        bool found = _builder.Input.Pointer.TryGetRay(out Ray ray);

        found.Should().BeTrue();
        ray.Origin.X.Should().BeApproximately(2.5f, 0.001f, "a quarter of the 10 m across from the middle");
        ray.Origin.Y.Should().BeApproximately(9.9f, 0.001f, "it starts on the near plane");
        ray.Origin.Z.Should().BeApproximately(0, 0.001f);
        Close(ray.Direction, new Vector3(0, -1, 0)).Should().BeTrue();
        _builder.Input.Pointer.Hovered.Should().Be(Find("0000000000000002"));
        _builder.Input.Pointer.HoverHit.Point.Y.Should().BeApproximately(1, 0.01f, "the top of the crate");
    }

    [Fact]
    public void APerspectiveCamerasRaySpreadsFromItsPlaceByItsField()
    {
        Build("00000000000000c2");

        _builder.Point(100, 0);
        _builder.Frame();
        _builder.Input.Pointer.TryGetRay(out Ray ray);

        ray.Origin.Should().Be(new Vector3(0, 10, 0));
        Close(ray.Direction, Vector3.Normalize(new Vector3(1, -1, -1))).Should().BeTrue("the top right corner of a square view of 90 degrees");
        _builder.Input.Pointer.Hovered.Should().Be(Find("0000000000000001"));
    }

    [Fact]
    public void ThePointerOverTheInterfaceOrWithNoCameraShownHoversNothing()
    {
        Build("00000000000000c1");
        _builder.Point(50, 50);
        _builder.Frame();
        _builder.Input.Pointer.Hovered.IsNone.Should().BeFalse();

        _builder.Input.Pointer.TellOver(true);
        _builder.Frame();
        _builder.Input.Pointer.Hovered.IsNone.Should().BeTrue();

        _builder.Input.Pointer.TellOver(false);
        _builder.Game.Direction!.Show(Entity.None);
        _builder.Frame();
        _builder.Input.Pointer.TryGetRay(out Ray _).Should().BeFalse();
        _builder.Input.Pointer.Hovered.IsNone.Should().BeTrue();
    }

    [Fact]
    public void ThePointerPassesWhatCarriesItsTag()
    {
        Build("00000000000000c1");
        _builder.Point(75, 50);
        _builder.Frame();
        Tag through = _builder.Game.Tags.Declare("Pointer.Through");
        _builder.Game.EntityTags.Grant(Find("0000000000000002"), through);
        _builder.Input.Pointer.Pick(LayerMask.Solids, out RayHit crate).Should().BeTrue();

        _builder.Input.Pointer.Through = through;
        _builder.Input.Pointer.Pick(LayerMask.Solids, out RayHit ground).Should().BeTrue();

        crate.Entity.Should().Be(Find("0000000000000002"));
        ground.Entity.Should().Be(Find("0000000000000001"));
        ground.Distance.Should().BeApproximately(9.9f, 0.01f, "from the near plane");
    }

    [Fact]
    public void FindsWhatIsHoveredOnceAFrameAndPicksOnTheLayersAsked()
    {
        Build("00000000000000c1");
        _builder.Point(75, 50);
        _builder.Frame();

        Entity first = _builder.Input.Pointer.Hovered;
        Entity second = _builder.Input.Pointer.Hovered;
        bool picked = _builder.Input.Pointer.Pick(LayerMask.Of(PhysicsLayerType.Moving), out RayHit _);
        InputStatistics statistics = new InputStatistics();
        _builder.Input.GetStatistics(ref statistics);

        first.Should().Be(second);
        picked.Should().BeFalse("the crate and the ground are static");
        statistics.Casts.Should().Be(2, "the hover once, the pick once");
    }

    [Fact]
    public void FindsWhereAPointOfTheWorldIsSeen()
    {
        Build("00000000000000c1");
        _builder.Frame();

        bool above = _builder.Input.Pointer.TryGetPixel(new Vector3(2.5f, 0.5f, 0), out Vector2 straight);
        bool behind = _builder.Input.Pointer.TryGetPixel(new Vector3(0, 12, 0), out Vector2 _);
        _builder.Game.Direction!.Show(Find("00000000000000c2"));
        _builder.Frame();
        _builder.Input.Pointer.TryGetPixel(new Vector3(5, 0, -5), out Vector2 spread);
        _builder.Input.Pointer.TryGetRay(spread, out Ray back);

        above.Should().BeTrue();
        Close(new Vector3(straight, 0), new Vector3(75, 50, 0)).Should().BeTrue();
        behind.Should().BeFalse("it stands behind the camera");
        Close(new Vector3(spread, 0), new Vector3(75, 25, 0)).Should().BeTrue();
        Close(back.Direction, Vector3.Normalize(new Vector3(5, -10, -5))).Should().BeTrue("the ray through that pixel goes back through the point");
    }

    [Fact]
    public void TellsWhichWayAPointBehindTheCameraLies()
    {
        Build("00000000000000c2");
        _builder.Frame();

        bool found = _builder.Input.Pointer.TryGetPixel(new Vector3(3, 12, -1), out Vector2 pixel, out bool behind);
        bool ahead = _builder.Input.Pointer.TryGetPixel(new Vector3(5, 0, -5), out Vector2 seen, out bool behindToo);

        found.Should().BeTrue();
        behind.Should().BeTrue();
        pixel.X.Should().BeGreaterThan(50, "it lies to the camera's right");
        pixel.Y.Should().BeLessThan(50, "and toward the screen's top");
        ahead.Should().BeTrue();
        behindToo.Should().BeFalse();
        Close(new Vector3(seen, 0), new Vector3(75, 25, 0)).Should().BeTrue();
    }

    [Fact]
    public void FollowsTheScreensSize()
    {
        Build("00000000000000c1");

        _builder.Input.Pointer.SetScreen(200, 100);
        _builder.Point(150, 50);
        _builder.Frame();
        _builder.Input.Pointer.TryGetRay(out Ray ray);

        ray.Origin.X.Should().BeApproximately(5, 0.001f, "a wide screen shows 20 m across");
        _builder.Input.Pointer.ScreenWidth.Should().Be(200);
    }

    private void Build(string camera)
    {
        _builder.WithScene(Scene);
        _builder.Build();
        _builder.Game.Direction!.Show(Find(camera));
        _builder.Input.Pointer.SetScreen(100, 100);
    }

    private Entity Find(string id)
    {
        EntityId parsed;
        EntityId.TryParse(id, out parsed);
        return _builder.Game.Names.Find(parsed);
    }

    private static bool Close(Vector3 actual, Vector3 expected)
    {
        return Vector3.Distance(actual, expected) < 0.001f;
    }

    [Fact]
    public void PointsIntoThePictureShownWhileOneCameraBlendsIntoAnother()
    {
        const string Two = """
            {
              "entities": [
                { "id": "00000000000000c1", "transform": { "position": [0, 0, 10] }, "camera": { "projection": "orthographic", "height": 10, "near": 0.1, "far": 50 } },
                { "id": "00000000000000c2", "transform": { "position": [30, 0, 10] }, "camera": { "projection": "orthographic", "height": 10, "near": 0.1, "far": 50 } }
              ]
            }
            """;
        _builder.WithScene(Two);
        _builder.Build();
        DirectionManager direction = _builder.Game.Direction!;
        direction.Show(Find("00000000000000c1"));
        _builder.Input.Pointer.SetScreen(100, 100);
        _builder.Point(50, 50);
        _builder.Frame();
        CameraSetup from = direction.Picture;

        direction.ShowBetween(in from, Find("00000000000000c2"), 0.5f, 0);
        _builder.Frame();
        _builder.Input.Pointer.TryGetRay(out Ray ray);
        _builder.Input.Pointer.TryGetPixel(new Vector3(15, 0, 0), out Vector2 pixel);

        ray.Origin.X.Should().BeApproximately(15, 0.001f);
        Vector2.Distance(pixel, new Vector2(50, 50)).Should().BeLessThan(0.01f);
    }
}
