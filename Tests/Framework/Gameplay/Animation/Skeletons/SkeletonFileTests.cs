using System;
using System.IO;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Skeletons;

public sealed class SkeletonFileTests
{
    [Fact]
    public void ReadsWhatItCanAndTellsTheRest()
    {
        string json = """
            {
              "joints": [ { "name": "root", "scale": [1, 0, 1] }, { "name": "spine", "parent": "root", "rotation": "up", "translation": [0, 1, 0] } ],
              "masks": { "Upper": { "branches": { "spine": 7 }, "joints": { "root": "half" } }, "Lower": 3 },
              "mirror": { "axis": "W", "pairs": { "hand_l": 4 } }
            }
            """;
        using MemoryStream stream = AnimationTestFiles.ToStream(json);

        SkeletonFile file = SkeletonFile.Read(stream, "Body.slskeleton");

        file.Joints[0].Scale.Should().Be(Vector3.One);
        file.Joints[1].Rotation.Should().Be(Quaternion.Identity);
        file.Joints[1].Translation.Should().Be(Vector3.UnitY);
        file.Masks["Upper"].Branches["spine"].Should().BeInRange(0, 1);
        file.Mirror.Axis.Should().Be(MirrorAxis.X);
        file.Problems.Should().Contain(static problem => problem.Contains("scale"));
        file.Problems.Should().Contain(static problem => problem.Contains("rotation"));
        file.Problems.Should().Contain(static problem => problem.Contains("spine"));
        file.Problems.Should().Contain(static problem => problem.Contains("axis"));
        file.Problems.Should().HaveCountGreaterThanOrEqualTo(6);
    }

    [Fact]
    public void AJointWithoutANameIsRefused()
    {
        using MemoryStream stream = AnimationTestFiles.ToStream("""{ "joints": [ { "parent": "root" } ] }""");

        Action read = () => SkeletonFile.Read(stream, "Body.slskeleton");

        read.Should().Throw<InvalidDataException>().WithMessage("*Body.slskeleton*no name*");
    }
}
