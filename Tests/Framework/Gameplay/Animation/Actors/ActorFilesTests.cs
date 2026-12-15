using System;
using System.IO;
using Straylight.Framework.Gameplay.Animation.Actors;

namespace Straylight.Framework.Gameplay.Animation.Tests.Actors;

public sealed class ActorFilesTests : IDisposable
{
    private const string Humanoid = """
        {
          "$format": 1,
          "skeleton": "Animation/Humanoid.slskeleton",
          "setup": "Humanoid.slanim",
          "parts": { "Body": { "kind": "skin", "mesh": "Body.glb" } },
          "ik": {
            "limbs": { "Arm.Left": { "root": "upperarm_l", "end": "hand_l" } },
            "look": { "yaw": 80, "pitch": 45 }
          },
          "skinning": { "method": "linear", "maxWeights": 4 }
        }
        """;

    private const string Protagonist = """
        {
          "extends": "Humanoid.slactor",
          "parts": { "Coat": { "kind": "skin", "mesh": "Coat.glb", "hides": ["Torso"] } },
          "ik": { "look": { "yaw": 60 } }
        }
        """;

    private readonly ActorFilesTestsBuilder _builder = new ActorFilesTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ReadsAFileThatExtendsNothing()
    {
        ActorFiles files = _builder.WithFile("Humanoid.slactor", Humanoid).Build();
        AnimationReader reader = AnimationTestFiles.CreateReader();

        ActorFile file = files.Read("Humanoid.slactor", reader);

        reader.Problems.Should().BeEmpty();
        file.Skeleton.Should().Be("Animation/Humanoid.slskeleton");
        file.Parts["Body"].Mesh.Should().Be("Body.glb");
        file.Ik.Limbs["Arm.Left"].Solver.Should().Be(IkSolver.TwoBone);
        file.Skinning.Method.Should().Be(SkinMethodType.Linear);
    }

    [Fact]
    public void LaysAFileOverWhatItExtends()
    {
        ActorFiles files = _builder.WithFile("Humanoid.slactor", Humanoid).WithFile("Protagonist.slactor", Protagonist).Build();

        ActorFile file = files.Read("Protagonist.slactor", AnimationTestFiles.CreateReader());

        file.Extends.Should().Be("Humanoid.slactor");
        file.Setup.Should().Be("Humanoid.slanim");
        file.Parts.Keys.Should().Equal("Body", "Coat");
        file.Parts["Coat"].Hides.Should().Equal("Torso");
        file.Ik.Look.Yaw.Should().Be(60);
        file.Ik.Look.Pitch.Should().Be(45);
        file.Ik.Limbs.Should().ContainKey("Arm.Left");
    }

    [Fact]
    public void AFileThatExtendsItselfThrows()
    {
        ActorFiles files = _builder.WithFile("A.slactor", """{ "extends": "B.slactor" }""").WithFile("B.slactor", """{ "extends": "A.slactor" }""").Build();

        Action read = () => files.Read("A.slactor", AnimationTestFiles.CreateReader());

        read.Should().Throw<InvalidDataException>().WithMessage("*A.slactor*");
    }

    [Fact]
    public void AFileOfANewerFormatThrows()
    {
        ActorFiles files = _builder.WithFile("New.slactor", """{ "$format": 99 }""").Build();

        Action read = () => files.Read("New.slactor", AnimationTestFiles.CreateReader());

        read.Should().Throw<InvalidDataException>().WithMessage("*format 99*");
    }

    [Fact]
    public void AMissingFileThrows()
    {
        ActorFiles files = _builder.WithFile("Orphan.slactor", """{ "extends": "Gone.slactor" }""").Build();

        Action read = () => files.Read("Orphan.slactor", AnimationTestFiles.CreateReader());

        read.Should().Throw<FileNotFoundException>().WithMessage("*Gone.slactor*");
    }

    [Fact]
    public void AValueOfTheWrongKindIsAProblemAndKeepsWhatItExtends()
    {
        ActorFiles files = _builder.WithFile("Humanoid.slactor", Humanoid).WithFile("Typo.slactor", """{ "extends": "Humanoid.slactor", "setup": 3 }""").Build();
        AnimationReader reader = AnimationTestFiles.CreateReader();

        ActorFile file = files.Read("Typo.slactor", reader);

        reader.Problems.Should().ContainSingle().Which.Should().Contain("setup");
        file.Setup.Should().BeEmpty("the number laid over the text leaves none");
    }
}
