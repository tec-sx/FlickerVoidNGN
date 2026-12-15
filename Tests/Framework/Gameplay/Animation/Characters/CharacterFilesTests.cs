using System;
using System.IO;
using Straylight.Framework.Gameplay.Animation.Characters;

namespace Straylight.Framework.Gameplay.Animation.Tests.Characters;

public sealed class CharacterFilesTests : IDisposable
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
          "extends": "Humanoid.slcharacter",
          "parts": { "Coat": { "kind": "skin", "mesh": "Coat.glb", "hides": ["Torso"] } },
          "ik": { "look": { "yaw": 60 } }
        }
        """;

    private readonly CharacterFilesTestsBuilder _builder = new CharacterFilesTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ReadsAFileThatExtendsNothing()
    {
        CharacterFiles files = _builder.WithFile("Humanoid.slcharacter", Humanoid).Build();
        AnimationReader reader = AnimationTestFiles.CreateReader();

        CharacterFile file = files.Read("Humanoid.slcharacter", reader);

        reader.Problems.Should().BeEmpty();
        file.Skeleton.Should().Be("Animation/Humanoid.slskeleton");
        file.Parts["Body"].Mesh.Should().Be("Body.glb");
        file.Ik.Limbs["Arm.Left"].Solver.Should().Be(IkSolver.TwoBone);
        file.Skinning.Method.Should().Be(SkinMethodType.Linear);
    }

    [Fact]
    public void LaysAFileOverWhatItExtends()
    {
        CharacterFiles files = _builder.WithFile("Humanoid.slcharacter", Humanoid).WithFile("Protagonist.slcharacter", Protagonist).Build();

        CharacterFile file = files.Read("Protagonist.slcharacter", AnimationTestFiles.CreateReader());

        file.Extends.Should().Be("Humanoid.slcharacter");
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
        CharacterFiles files = _builder.WithFile("A.slcharacter", """{ "extends": "B.slcharacter" }""").WithFile("B.slcharacter", """{ "extends": "A.slcharacter" }""").Build();

        Action read = () => files.Read("A.slcharacter", AnimationTestFiles.CreateReader());

        read.Should().Throw<InvalidDataException>().WithMessage("*A.slcharacter*");
    }

    [Fact]
    public void AFileOfANewerFormatThrows()
    {
        CharacterFiles files = _builder.WithFile("New.slcharacter", """{ "$format": 99 }""").Build();

        Action read = () => files.Read("New.slcharacter", AnimationTestFiles.CreateReader());

        read.Should().Throw<InvalidDataException>().WithMessage("*format 99*");
    }

    [Fact]
    public void AMissingFileThrows()
    {
        CharacterFiles files = _builder.WithFile("Orphan.slcharacter", """{ "extends": "Gone.slcharacter" }""").Build();

        Action read = () => files.Read("Orphan.slcharacter", AnimationTestFiles.CreateReader());

        read.Should().Throw<FileNotFoundException>().WithMessage("*Gone.slcharacter*");
    }

    [Fact]
    public void AValueOfTheWrongKindIsAProblemAndKeepsWhatItExtends()
    {
        CharacterFiles files = _builder.WithFile("Humanoid.slcharacter", Humanoid).WithFile("Typo.slcharacter", """{ "extends": "Humanoid.slcharacter", "setup": 3 }""").Build();
        AnimationReader reader = AnimationTestFiles.CreateReader();

        CharacterFile file = files.Read("Typo.slcharacter", reader);

        reader.Problems.Should().ContainSingle().Which.Should().Contain("setup");
        file.Setup.Should().BeEmpty("the number laid over the text leaves none");
    }
}
