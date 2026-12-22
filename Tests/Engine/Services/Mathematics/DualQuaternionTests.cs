using System.Numerics;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Services.Tests.Mathematics;

public class DualQuaternionTests
{
    [Fact]
    public void MovesAPointAsItsRotationAndTranslationDo()
    {
        Quaternion rotation = Quaternion.CreateFromYawPitchRoll(0.9f, -0.4f, 0.3f);
        Vector3 translation = new Vector3(1, -2, 3);
        DualQuaternion dual = DualQuaternion.Create(rotation, translation);
        Vector3 point = new Vector3(0.3f, 1.2f, -0.7f);

        Vector3 moved = dual.Transform(point);

        Vector3 expected = Vector3.Transform(point, rotation) + translation;
        moved.Should().BeApproximately(expected, 1e-5f);
    }

    [Fact]
    public void GivesBackItsTranslation()
    {
        DualQuaternion dual = DualQuaternion.Create(Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1.3f), new Vector3(4, 5, -6));

        dual.Translation.Should().BeApproximately(new Vector3(4, 5, -6), 1e-5f);
    }

    [Fact]
    public void BlendingTwoEqualHalvesOfOneTransformGivesThatTransform()
    {
        DualQuaternion dual = DualQuaternion.Create(Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.8f), new Vector3(0, 1, 0));
        DualQuaternion flipped = new DualQuaternion(-dual.Real, -dual.Dual);

        DualQuaternion blended = DualQuaternion.Blend(dual, 0.5f, flipped, 0.5f);

        blended.Transform(Vector3.UnitZ).Should().BeApproximately(dual.Transform(Vector3.UnitZ), 1e-5f);
    }
}
