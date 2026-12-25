using System.Numerics;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Services.Tests.Mathematics;

public sealed class FrustumTests
{
    private static readonly Vector3 HalfUnit = new Vector3(0.5f);

    [Fact]
    public void HoldsBoxesInAPerspectiveViewAndNotThoseBesideBehindOrBeyondIt()
    {
        Matrix4x4 view = Matrix4x4.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY);
        Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 2, 1, 0.1f, 100);
        Frustum frustum = new Frustum(view * projection);

        frustum.Intersects(Around(new Vector3(0, 0, -10))).Should().BeTrue();
        frustum.Intersects(Around(new Vector3(-10, 0, -10))).Should().BeTrue("it straddles the left side");
        frustum.Intersects(Around(new Vector3(20, 0, -10))).Should().BeFalse("it lies beside the view");
        frustum.Intersects(Around(new Vector3(0, 0, 10))).Should().BeFalse("it lies behind the camera");
        frustum.Intersects(Around(new Vector3(0, 0, -200))).Should().BeFalse("it lies beyond the far plane");
    }

    [Fact]
    public void HoldsBoxesInAnOrthographicViewAndNotThoseOutsideIt()
    {
        Matrix4x4 view = Matrix4x4.CreateLookAt(new Vector3(0, 0, 10), Vector3.Zero, Vector3.UnitY);
        Matrix4x4 projection = Matrix4x4.CreateOrthographic(10, 10, 0.1f, 50);
        Frustum frustum = new Frustum(view * projection);

        frustum.Intersects(Around(Vector3.Zero)).Should().BeTrue();
        frustum.Intersects(Around(new Vector3(5.2f, 0, 0))).Should().BeTrue("it straddles the right side");
        frustum.Intersects(Around(new Vector3(0, 6, 0))).Should().BeFalse("it lies above the view");
        frustum.Intersects(Around(new Vector3(0, 0, -45))).Should().BeFalse("it lies beyond the far plane");
        frustum.Intersects(Bounds.Empty).Should().BeFalse();
    }

    [Fact]
    public void CullsManySpheresAtOnceAsItDoesOne()
    {
        Matrix4x4 view = Matrix4x4.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY);
        Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 2, 1, 0.1f, 100);
        Frustum frustum = new Frustum(view * projection);
        int count = 37;
        float[] x = new float[count];
        float[] y = new float[count];
        float[] z = new float[count];
        float[] radius = new float[count];
        for (int index = 0; index < count; index++)
        {
            x[index] = (index % 7) * 6 - 18;
            y[index] = 0;
            z[index] = -10 - (index % 5) * 30;
            radius[index] = 0.5f;
        }

        int[] visible = new int[count];
        int found = frustum.CullSpheres(x, y, z, radius, visible);

        List<int> expected = new List<int>();
        for (int index = 0; index < count; index++)
        {
            Vector3 center = new Vector3(x[index], y[index], z[index]);
            Bounds box = new Bounds(center - new Vector3(0.5f), center + new Vector3(0.5f));
            if (frustum.Intersects(box))
            {
                expected.Add(index);
            }
        }

        visible.Take(found).Should().Equal(expected);
        found.Should().BeGreaterThan(0).And.BeLessThan(count);
    }

    private static Bounds Around(Vector3 center)
    {
        return new Bounds(center - HalfUnit, center + HalfUnit);
    }
}
