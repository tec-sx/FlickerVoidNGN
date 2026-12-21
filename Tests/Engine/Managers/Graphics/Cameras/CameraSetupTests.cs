using System.Numerics;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Cameras;

namespace Straylight.Engine.Managers.Graphics.Tests.Cameras;

/// <summary>A camera is whole when the renderer can draw through it.</summary>
public sealed class CameraSetupTests
{
    [Fact]
    public void ACameraOfFiniteNumbersAndALensThatShowsSomethingIsWhole()
    {
        CameraSetup flat = CameraSetup.FromPose(CameraProjection.Orthographic(4, 0.1f, 50), new Vector3(0, 10, 0), Quaternion.Identity);
        CameraSetup deep = CameraSetup.FromPose(CameraProjection.Perspective(60, 0.1f, 50), new Vector3(0, 10, 0), Quaternion.Identity);
        CameraSetup behind = CameraSetup.FromPose(CameraProjection.Orthographic(4, -10, 50), Vector3.Zero, Quaternion.Identity);

        flat.IsWhole.Should().BeTrue();
        deep.IsWhole.Should().BeTrue();
        behind.IsWhole.Should().BeTrue("an orthographic lens may start behind the camera");
    }

    [Theory]
    [InlineData(float.NaN, 0.1f, 50f)]
    [InlineData(0f, 0.1f, 50f)]
    [InlineData(-4f, 0.1f, 50f)]
    [InlineData(float.PositiveInfinity, 0.1f, 50f)]
    [InlineData(4f, float.NaN, 50f)]
    [InlineData(4f, 0.1f, float.NaN)]
    [InlineData(4f, 0.1f, float.PositiveInfinity)]
    [InlineData(4f, 50f, 50f)]
    [InlineData(4f, 50f, 0.1f)]
    public void AnOrthographicLensThatShowsNothingIsNotWhole(float height, float near, float far)
    {
        CameraSetup camera = CameraSetup.FromPose(CameraProjection.Orthographic(height, near, far), Vector3.Zero, Quaternion.Identity);

        camera.IsWhole.Should().BeFalse();
    }

    [Theory]
    [InlineData(float.NaN, 0.1f, 50f)]
    [InlineData(0f, 0.1f, 50f)]
    [InlineData(-30f, 0.1f, 50f)]
    [InlineData(180f, 0.1f, 50f)]
    [InlineData(60f, 0f, 50f)]
    [InlineData(60f, -1f, 50f)]
    [InlineData(60f, float.NaN, 50f)]
    [InlineData(60f, 0.1f, 0.1f)]
    [InlineData(60f, 0.1f, float.PositiveInfinity)]
    public void APerspectiveLensThatShowsNothingIsNotWhole(float angle, float near, float far)
    {
        CameraSetup camera = CameraSetup.FromPose(CameraProjection.Perspective(angle, near, far), Vector3.Zero, Quaternion.Identity);

        camera.IsWhole.Should().BeFalse();
    }

    [Fact]
    public void AViewOrAPositionThatIsNotFiniteIsNotWhole()
    {
        CameraProjection lens = CameraProjection.Orthographic(4, 0.1f, 50);
        Matrix4x4 view = Matrix4x4.Identity;
        view.M34 = float.NegativeInfinity;
        CameraSetup odd = new CameraSetup(lens, view, Vector3.Zero);
        CameraSetup nowhere = new CameraSetup(lens, Matrix4x4.Identity, new Vector3(0, float.NaN, 0));

        odd.IsWhole.Should().BeFalse();
        nowhere.IsWhole.Should().BeFalse();
    }
}
