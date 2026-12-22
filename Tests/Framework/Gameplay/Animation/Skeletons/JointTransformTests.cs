using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Skeletons;

public class JointTransformTests
{
    [Fact]
    public void PlacingAChildInItsParentMatchesMultiplyingTheirMatrices()
    {
        JointTransform parent = new JointTransform(Quaternion.CreateFromYawPitchRoll(0.4f, -0.2f, 0.9f), new Vector3(1, 2, 3), new Vector3(2));
        JointTransform child = new JointTransform(Quaternion.CreateFromYawPitchRoll(-1.1f, 0.3f, 0.2f), new Vector3(0.5f, -1, 0.25f), Vector3.One);

        JointTransform placed = JointTransform.Combine(parent, child);

        Matrix4x4 expected = child.ToMatrix() * parent.ToMatrix();
        placed.ToMatrix().Should().BeApproximately(expected, 1e-4f);
    }

    [Fact]
    public void TheInverseUndoesATransform()
    {
        JointTransform transform = new JointTransform(Quaternion.CreateFromYawPitchRoll(0.7f, 0.1f, -0.5f), new Vector3(-3, 1, 4), Vector3.One);

        JointTransform both = JointTransform.Combine(transform, transform.Inverse());

        both.ToMatrix().Should().BeApproximately(Matrix4x4.Identity, 1e-5f);
    }

    [Fact]
    public void ReadsBackFromItsMatrix()
    {
        JointTransform transform = new JointTransform(Quaternion.CreateFromYawPitchRoll(0.2f, 1.2f, -0.3f), new Vector3(5, -2, 0.5f), new Vector3(1.5f));

        JointTransform read = JointTransform.FromMatrix(transform.ToMatrix());

        read.ToMatrix().Should().BeApproximately(transform.ToMatrix(), 1e-4f);
    }

    [Fact]
    public void AFlattenedJointsInverseHasNumbers()
    {
        JointTransform flat = new JointTransform(Quaternion.Identity, Vector3.UnitY, new Vector3(1, 0, 2));

        JointTransform inverse = flat.Inverse();

        inverse.Scale.Should().Be(new Vector3(1, 0, 0.5f));
        inverse.Translation.Should().Be(Vector3.Zero);
    }
}
