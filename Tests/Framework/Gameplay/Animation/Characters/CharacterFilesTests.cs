using System;
using System.IO;
using Straylight.Framework.Gameplay.Animation.Characters;

namespace Straylight.Framework.Gameplay.Animation.Tests.Characters;

public sealed class CharacterFilesTests : IDisposable
{
    private const string Humanoid = """
        {
          "$format": 1,
          "skeleton": "Animation/Humanoid.fvskeleton",
          "setup": "Humanoid.fvanim",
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
          "extends": "Humanoid.fvcharacter",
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
        CharacterFiles files = _builder.WithFile("Humanoid.fvcharacter", Humanoid).Build();
        AnimationReader reader = AnimationTestFiles.CreateReader();

        CharacterFile file = files.Read("Humanoid.fvcharacter", reader);

        reader.Problems.Should().BeEmpty();
        file.Skeleton.Should().Be("Animation/Humanoid.fvskeleton");
        file.Parts["Body"].Mesh.Should().Be("Body.glb");
        file.Ik.Limbs["Arm.Left"].Solver.Should().Be(IkSolver.TwoBone);
        file.Skinning.Method.Should().Be(SkinMethodType.Linear);
    }

    [Fact]
    public void LaysAFileOverWhatItExtends()
    {
        CharacterFiles files = _builder.WithFile("Humanoid.fvcharacter", Humanoid).WithFile("Protagonist.fvcharacter", Protagonist).Build();

        CharacterFile file = files.Read("Protagonist.fvcharacter", AnimationTestFiles.CreateReader());

        file.Extends.Should().Be("Humanoid.fvcharacter");
        file.Setup.Should().Be("Humanoid.fvanim");
        file.Parts.Keys.Should().Equal("Body", "Coat");
        file.Parts["Coat"].Hides.Should().Equal("Torso");
        file.Ik.Look.Yaw.Should().Be(60);
        file.Ik.Look.Pitch.Should().Be(45);
        file.Ik.Limbs.Should().ContainKey("Arm.Left");
    }

    [Fact]
    public void AFileThatExtendsItselfThrows()
    {
        CharacterFiles files = _builder.WithFile("A.fvcharacter", """{ "extends": "B.fvcharacter" }""").WithFile("B.fvcharacter", """{ "extends": "A.fvcharacter" }""").Build();

        Action read = () => files.Read("A.fvcharacter", AnimationTestFiles.CreateReader());

        read.Should().Throw<InvalidDataException>().WithMessage("*A.fvcharacter*");
    }

    [Fact]
    public void AFileOfANewerFormatThrows()
    {
        CharacterFiles files = _builder.WithFile("New.fvcharacter", """{ "$format": 99 }""").Build();

        Action read = () => files.Read("New.fvcharacter", AnimationTestFiles.CreateReader());

        read.Should().Throw<InvalidDataException>().WithMessage("*format 99*");
    }

    [Fact]
    public void AMissingFileThrows()
    {
        CharacterFiles files = _builder.WithFile("Orphan.fvcharacter", """{ "extends": "Gone.fvcharacter" }""").Build();

        Action read = () => files.Read("Orphan.fvcharacter", AnimationTestFiles.CreateReader());

        read.Should().Throw<FileNotFoundException>().WithMessage("*Gone.fvcharacter*");
    }

    [Fact]
    public void AValueOfTheWrongKindIsAProblemAndKeepsWhatItExtends()
    {
        CharacterFiles files = _builder.WithFile("Humanoid.fvcharacter", Humanoid).WithFile("Typo.fvcharacter", """{ "extends": "Humanoid.fvcharacter", "setup": 3 }""").Build();
        AnimationReader reader = AnimationTestFiles.CreateReader();

        CharacterFile file = files.Read("Typo.fvcharacter", reader);

        reader.Problems.Should().ContainSingle().Which.Should().Contain("setup");
        file.Setup.Should().BeEmpty("the number laid over the text leaves none");
    }
}
