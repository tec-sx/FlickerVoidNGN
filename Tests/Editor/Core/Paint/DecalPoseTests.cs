using System;
using System.Numerics;

using Straylight.Editor.Core.Paint;

namespace Straylight.Editor.Core.Tests.Paint;

public sealed class DecalPoseTests
{
    private static readonly float Half = MathF.Sqrt(0.5f);

    [Fact]
    public void OnAWallItStandsUprightAndFacesAwayFromIt()
    {
        Matrix4x4 tilted = Matrix4x4.CreateFromYawPitchRoll(0.4f, 0.3f, 1.2f);

        Quaternion pose = Lay(Vector3.UnitX, tilted, Vector3.UnitZ, 0);

        IsNear(pose, Vector3.UnitZ, Vector3.UnitX).Should().BeTrue("its picture faces the way the wall does");
        IsNear(pose, Vector3.UnitY, Vector3.UnitY).Should().BeTrue("however the thing itself stands");
        IsNear(pose, Vector3.UnitX, -Vector3.UnitZ).Should().BeTrue();
    }

    [Fact]
    public void OnARoofItsTopIsUpTheSlope()
    {
        Vector3 normal = new Vector3(0, Half, Half);

        Quaternion pose = Lay(normal, Matrix4x4.Identity, -Vector3.UnitX, 0);

        IsNear(pose, Vector3.UnitY, new Vector3(0, Half, -Half)).Should().BeTrue("from wherever it is seen");
        IsNear(pose, Vector3.UnitX, Vector3.UnitX).Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 0, -1)]
    [InlineData(40, 0, -1)]
    [InlineData(50, -1, 0)]
    [InlineData(180, 0, 1)]
    [InlineData(-90, 1, 0)]
    public void OnTheGroundItLiesAlongTheThingAsNearToUprightAsThatIsSeen(float cameraYaw, float x, float z)
    {
        // Turned by ten degrees, larger than life and higher up: only its axes count.
        Matrix4x4 turned = Matrix4x4.CreateScale(3) * Matrix4x4.CreateRotationY(Radians(10)) * Matrix4x4.CreateTranslation(5, 6, 7);
        Vector3 right = Vector3.Transform(Vector3.UnitX, Matrix4x4.CreateRotationY(Radians(cameraYaw + 10)));

        Quaternion pose = Lay(Vector3.UnitY, turned, right, 0);

        Vector3 top = Vector3.TransformNormal(new Vector3(x, 0, z), Matrix4x4.CreateRotationY(Radians(10)));
        IsNear(pose, Vector3.UnitY, top).Should().BeTrue();
        IsNear(pose, Vector3.UnitZ, Vector3.UnitY).Should().BeTrue();
    }

    [Fact]
    public void UnderACeilingItReadsForWhoLooksUp()
    {
        Quaternion pose = Lay(-Vector3.UnitY, Matrix4x4.Identity, Vector3.UnitX, 0);

        IsNear(pose, Vector3.UnitX, Vector3.UnitX).Should().BeTrue("left to right as on the screen");
        IsNear(pose, Vector3.UnitY, Vector3.UnitZ).Should().BeTrue("its top is overhead, nearer than its foot");
    }

    [Fact]
    public void OnAThingWithoutAWayItIsAsTheScreenHasIt()
    {
        Vector3 right = new Vector3(Half, 0, Half);

        Quaternion pose = Lay(Vector3.UnitY, default, right, 0);

        IsNear(pose, Vector3.UnitX, right).Should().BeTrue();
    }

    [Fact]
    public void ATurnGoesCounterclockwiseAsOneSeesIt()
    {
        Quaternion pose = Lay(Vector3.UnitZ, Matrix4x4.Identity, Vector3.UnitX, 90);

        IsNear(pose, Vector3.UnitY, -Vector3.UnitX).Should().BeTrue();
        IsNear(pose, Vector3.UnitX, Vector3.UnitY).Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(135)]
    [InlineData(-170)]
    public void TheTurnOfOneLaidIsFoundAgain(float degrees)
    {
        Vector3 normal = Vector3.Normalize(new Vector3(0.5f, 0.2f, 0.9f));
        Vector3 up = DecalPose.FindUp(normal, Matrix4x4.Identity, Vector3.UnitX);

        float found = DecalPose.FindTurn(DecalPose.Turn(normal, up, degrees), up);

        found.Should().BeApproximately(degrees, 0.01f);
    }

    private static Quaternion Lay(Vector3 normal, in Matrix4x4 thing, Vector3 right, float degrees)
    {
        Vector3 up = DecalPose.FindUp(normal, in thing, right);
        return DecalPose.Turn(normal, up, degrees);
    }

    // Whether the turn takes the one way to the other.
    private static bool IsNear(Quaternion turn, Vector3 own, Vector3 wanted)
    {
        return Vector3.Distance(Vector3.Transform(own, turn), wanted) < 1e-4f;
    }

    private static float Radians(float degrees)
    {
        return float.DegreesToRadians(degrees);
    }
}
