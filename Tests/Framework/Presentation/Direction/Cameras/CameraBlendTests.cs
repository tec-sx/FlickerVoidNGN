using System;
using System.Numerics;
using AwesomeAssertions;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Framework.Presentation.Direction.Cameras;

namespace Straylight.Framework.Presentation.Direction.Tests.Cameras;

public sealed class CameraBlendTests
{
    private readonly CameraBlendTestsBuilder _builder = new CameraBlendTestsBuilder();

    [Fact]
    public void NoWeightIsThePictureFromAndAWholeOneThePictureTo()
    {
        CameraSetup from = _builder.Perspective(40, Vector3.Zero, 0);
        CameraSetup to = _builder.Perspective(60, new Vector3(10, 0, 0), 90);

        CameraSetup none = CameraBlend.Between(in from, in to, 0);
        CameraSetup whole = CameraBlend.Between(in from, in to, 1);

        none.Position.Should().Be(from.Position);
        whole.Position.Should().Be(to.Position);
        whole.Projection.FieldOfView.Should().Be(60);
        CameraBlendTestsBuilder.Close(whole.View, to.View).Should().BeTrue();
    }

    [Fact]
    public void HalfWayStandsBetweenTurnsHalfTheShortWayAndWidensHalfAsMuch()
    {
        CameraSetup from = _builder.Perspective(40, Vector3.Zero, 0);
        CameraSetup to = _builder.Perspective(60, new Vector3(10, 0, 0), 90);

        CameraSetup half = CameraBlend.Between(in from, in to, 0.5f);

        half.Position.X.Should().BeApproximately(5, 1e-4f);
        half.Projection.FieldOfView.Should().BeApproximately(50, 1e-4f);
        float heading = CameraBlendTestsBuilder.HeadingOf(CameraBlend.GetRotation(in half));
        heading.Should().BeApproximately(45, 0.01f);
    }

    [Fact]
    public void TheTurnOfAPictureIsReadBackFromItsView()
    {
        Quaternion turn = Quaternion.CreateFromYawPitchRoll(0.7f, -0.3f, 0.1f);
        CameraProjection lens = CameraProjection.Perspective(50, 0.1f, 100);
        CameraSetup setup = CameraSetup.FromPose(in lens, new Vector3(1, 2, 3), turn);

        Quaternion read = CameraBlend.GetRotation(in setup);

        MathF.Abs(Quaternion.Dot(read, turn)).Should().BeApproximately(1, 1e-4f);
    }

    [Fact]
    public void AnOrthographicHeightAndThePlanesBlendLikeTheField()
    {
        CameraSetup from = _builder.Orthographic(4, 0.1f, 50);
        CameraSetup to = _builder.Orthographic(8, 0.5f, 150);

        CameraSetup half = CameraBlend.Between(in from, in to, 0.5f);

        half.Projection.OrthographicHeight.Should().BeApproximately(6, 1e-4f);
        half.Projection.NearPlane.Should().BeApproximately(0.3f, 1e-4f);
        half.Projection.FarPlane.Should().BeApproximately(100, 1e-4f);
    }

    [Fact]
    public void PicturesOfTwoKindsOfLensSwapLensesHalfWay()
    {
        CameraSetup from = _builder.Orthographic(4, 0.1f, 50);
        CameraSetup to = _builder.Perspective(60, Vector3.Zero, 0);

        CameraSetup early = CameraBlend.Between(in from, in to, 0.4f);
        CameraSetup late = CameraBlend.Between(in from, in to, 0.6f);

        early.Projection.Kind.Should().Be(ProjectionKind.Orthographic);
        early.Projection.OrthographicHeight.Should().Be(4);
        late.Projection.Kind.Should().Be(ProjectionKind.Perspective);
        late.Projection.FieldOfView.Should().Be(60);
    }
}
