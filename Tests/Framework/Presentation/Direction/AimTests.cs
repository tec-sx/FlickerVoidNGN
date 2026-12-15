using System;
using System.Numerics;

namespace Straylight.Framework.Presentation.Direction.Tests;

public sealed class AimTests
{
    [Fact]
    public void ARotationTowardADirectionTurnsMinusZThereWithUpKeptUp()
    {
        Vector3 way = Vector3.Normalize(new Vector3(1, -1, 0));

        Quaternion aim = Aim.Toward(way, Quaternion.Identity);

        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, aim);
        Vector3.Distance(forward, way).Should().BeLessThan(1e-5f);
        Vector3 right = Vector3.Transform(Vector3.UnitX, aim);
        right.Y.Should().BeApproximately(0, 1e-5f, "it does not roll");
    }

    [Fact]
    public void StraightDownKeepsTheUpItHadAndNoWayKeepsTheTurn()
    {
        Quaternion facingEast = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2);

        Quaternion down = Aim.Toward(-Vector3.UnitY, facingEast);
        Quaternion none = Aim.Toward(Vector3.Zero, facingEast);

        Vector3.Distance(Vector3.Transform(-Vector3.UnitZ, down), -Vector3.UnitY).Should().BeLessThan(1e-5f);
        Vector3 top = Vector3.Transform(Vector3.UnitY, down);
        top.X.Should().BeGreaterThan(0.99f, "the top of the picture is where it looked before, east");
        none.Should().Be(facingEast);
    }
}
