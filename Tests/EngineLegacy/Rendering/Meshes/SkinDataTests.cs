using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.EngineLegacy.Rendering.Tests.Meshes;

public sealed class SkinDataTests
{
    [Fact]
    public void PacksEachVertexsJointsAndWeightsStrongestFirst()
    {
        SkinData skin = SkinData.Pack(4, [3, 700, 5, 0], [0.25f, 0.5f, 0.25f, 0]);

        skin.Stride.Should().Be(12);
        skin.VertexCount.Should().Be(1);
        int[] joints = [.. Enumerable.Range(0, 4).Select(slot => skin.GetJoint(0, slot))];
        float[] weights = [.. Enumerable.Range(0, 4).Select(slot => skin.GetWeight(0, slot))];
        joints.Should().Equal(700, 3, 5, 0);
        weights.Should().Equal(127 / 255f, 64 / 255f, 64 / 255f, 0);
    }

    [Fact]
    public void RoundsEachWeightToWithinA255thOfItsShareAddingUpToAWhole()
    {
        int[] joints = [0, 1, 2, 3, 4, 5, 6, 7];
        float[] weights = [8, 7, 6, 5, 4, 3, 2, 1];

        SkinData skin = SkinData.Pack(8, joints, weights);

        skin.Stride.Should().Be(24);
        int total = 0;
        for (int slot = 0; slot < 8; slot++)
        {
            float share = weights[slot] / 36;
            skin.GetWeight(0, slot).Should().BeApproximately(share, 1 / 255f);
            total += skin.Data[16 + slot];
        }

        total.Should().Be(255);
    }

    [Fact]
    public void GivesAVertexWithoutWeightWhollyToItsFirstJoint()
    {
        SkinData skin = SkinData.Pack(4, [9, 2, 3, 4], [0, 0, 0, 0]);

        skin.GetJoint(0, 0).Should().Be(9);
        skin.GetWeight(0, 0).Should().Be(1);
    }

    [Fact]
    public void NamesNoJointWhereAWeightRoundsToNothing()
    {
        SkinData skin = SkinData.Pack(4, [1, 2, 3, 4], [1, 0.0001f, 0, 0]);

        skin.GetJoint(0, 1).Should().Be(0, "a joint with no weight is left as the first, so a pose needs no more joints than the skin uses");
        skin.CountJoints().Should().Be(2);
    }

    [Fact]
    public void CountsTheJointsAPoseNeedsByTheHighestItNames()
    {
        SkinData skin = SkinData.Pack(4, [1, 0, 0, 0, 0, 6, 0, 0], [1, 0, 0, 0, 0.5f, 0.5f, 0, 0]);

        skin.CountJoints().Should().Be(7);
    }

    [Fact]
    public void TakesFourOrEightJointsAVertex()
    {
        Action pack = () => SkinData.Pack(2, [0, 1], [1, 0]);

        pack.Should().Throw<ArgumentOutOfRangeException>();
    }
}
