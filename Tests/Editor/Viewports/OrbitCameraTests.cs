using System.Numerics;

using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

public sealed class OrbitCameraTests
{
    [Fact]
    public void StandsAboveThePointAtItsDistanceAndLooksAtIt()
    {
        OrbitCamera camera = new OrbitCamera();
        camera.Target = new Vector3(1, 0, 2);
        camera.Distance = 10;

        Vector3 position = camera.Position;
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, camera.Rotation);

        Vector3.Distance(position, camera.Target).Should().BeApproximately(10, 1e-4f);
        position.Y.Should().BeGreaterThan(0);
        Vector3 toTarget = Vector3.Normalize(camera.Target - position);
        Vector3.Dot(forward, toTarget).Should().BeApproximately(1, 1e-4f);
    }

    [Fact]
    public void KeepsItsPitchShortOfStraightDown()
    {
        OrbitCamera camera = new OrbitCamera();

        camera.Orbit(10, 400);

        camera.Pitch.Should().Be(OrbitCamera.HighestPitch);
        camera.Yaw.Should().Be(55);
    }

    [Fact]
    public void ComesNearerByTheWheelAndNeverPastItsNearest()
    {
        OrbitCamera camera = new OrbitCamera();
        float height = camera.Height;

        camera.Zoom(1);
        camera.Height.Should().BeLessThan(height);
        camera.Zoom(200);

        camera.Height.Should().Be(OrbitCamera.SmallestHeight);
        camera.Distance.Should().Be(OrbitCamera.NearestDistance);
    }

    [Fact]
    public void SlidesThePointAcrossThePicture()
    {
        OrbitCamera camera = new OrbitCamera();
        camera.Yaw = 0;
        camera.Pitch = 0;
        camera.Height = 10;

        camera.Pan(0.1f, 0);

        camera.Target.X.Should().BeApproximately(-1, 1e-4f, "dragging right moves the world right, so the point goes left");
    }
}
