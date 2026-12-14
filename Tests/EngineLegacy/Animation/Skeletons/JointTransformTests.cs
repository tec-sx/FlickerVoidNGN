using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Skeletons;

public class JointTransformTests
{
    [Fact]
    public void PlacingAChildInItsParentMatchesMultiplyingTheirMatrices()
    {
        JointTransform parent = new(Quaternion.CreateFromYawPitchRoll(0.4f, -0.2f, 0.9f), new Vector3(1, 2, 3), new Vector3(2));
        JointTransform child = new(Quaternion.CreateFromYawPitchRoll(-1.1f, 0.3f, 0.2f), new Vector3(0.5f, -1, 0.25f), Vector3.One);

        JointTransform placed = JointTransform.Combine(parent, child);

        Matrix4x4 expected = child.ToMatrix() * parent.ToMatrix();
        placed.ToMatrix().Should().BeApproximately(expected, 1e-4f);
    }

    [Fact]
    public void TheInverseUndoesATransform()
    {
        JointTransform transform = new(Quaternion.CreateFromYawPitchRoll(0.7f, 0.1f, -0.5f), new Vector3(-3, 1, 4), Vector3.One);

        JointTransform both = JointTransform.Combine(transform, transform.Inverse());

        both.ToMatrix().Should().BeApproximately(Matrix4x4.Identity, 1e-5f);
    }

    [Fact]
    public void ReadsBackFromItsMatrix()
    {
        JointTransform transform = new(Quaternion.CreateFromYawPitchRoll(0.2f, 1.2f, -0.3f), new Vector3(5, -2, 0.5f), new Vector3(1.5f));

        JointTransform read = JointTransform.FromMatrix(transform.ToMatrix());

        read.ToMatrix().Should().BeApproximately(transform.ToMatrix(), 1e-4f);
    }
}
