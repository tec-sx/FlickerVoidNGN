using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Characters;

public sealed class CharacterFilesTests
{
    private const string Humanoid = """
        {
          "$format": 1,
          "skeleton": "Engine/Animation/Humanoid.fvskeleton",
          "setup": "Humanoid.fvanim",
          "parts": { "Body": { "kind": "Skin", "mesh": "Body.glb" } },
          "ik": {
            "limbs": { "Arm.Left": { "root": "upperarm_l", "end": "hand_l" } },
            "look": { "yaw": 80, "pitch": 45 }
          },
          "skinning": { "method": "Linear", "maxWeights": 4 }
        }
        """;

    private const string Protagonist = """
        {
          "extends": "Humanoid.fvcharacter",
          "parts": { "Coat": { "kind": "Skin", "mesh": "Coat.glb", "hides": ["Torso"] } },
          "ik": { "look": { "yaw": 60 } }
        }
        """;

    [Fact]
    public void ReadsAFileThatExtendsNothing()
    {
        CharacterFiles files = new CharacterFilesTestsBuilder().WithFile("Humanoid.fvcharacter", Humanoid).Build();

        CharacterFile file = files.Read("Humanoid.fvcharacter");

        file.Skeleton.Should().Be("Engine/Animation/Humanoid.fvskeleton");
        file.Parts["Body"].Mesh.Should().Be("Body.glb");
        file.Ik.Limbs["Arm.Left"].Solver.Should().Be(IkSolver.TwoBone);
        file.Skinning.Method.Should().Be(SkinMethod.Linear);
    }

    [Fact]
    public void LaysAFileOverWhatItExtends()
    {
        CharacterFiles files = new CharacterFilesTestsBuilder().WithFile("Humanoid.fvcharacter", Humanoid).WithFile("Protagonist.fvcharacter", Protagonist).Build();

        CharacterFile file = files.Read("Protagonist.fvcharacter");

        file.Extends.Should().Be("Humanoid.fvcharacter");
        file.Setup.Should().Be("Humanoid.fvanim");
        file.Parts.Keys.Should().Equal("Body", "Coat");
        file.Parts["Coat"].Hides.Should().Equal("Torso");
        file.Ik.Look.Yaw.Should().Be(60);
        file.Ik.Look.Pitch.Should().Be(45);
        file.Ik.Limbs.Should().ContainKey("Arm.Left");
    }

    [Fact]
    public void ListsWhatAFileChangesFromWhatItExtends()
    {
        CharacterFiles files = new CharacterFilesTestsBuilder().WithFile("Humanoid.fvcharacter", Humanoid).WithFile("Protagonist.fvcharacter", Protagonist).Build();

        IReadOnlyList<CharacterChange> changes = files.FindChanges("Protagonist.fvcharacter");

        changes.Select(static change => change.ToString()).Should().Equal("parts · Coat", "ik · look · yaw");
    }

    [Fact]
    public void AValueSetToWhatItExtendsAlreadyHasIsNoChange()
    {
        CharacterFiles files = new CharacterFilesTestsBuilder().WithFile("Humanoid.fvcharacter", Humanoid).WithFile("Same.fvcharacter", """{ "extends": "Humanoid.fvcharacter", "ik": { "look": { "pitch": 45 } } }""").Build();

        files.FindChanges("Same.fvcharacter").Should().BeEmpty();
    }

    [Fact]
    public void AFileThatExtendsNothingChangesNothing()
    {
        CharacterFiles files = new CharacterFilesTestsBuilder().WithFile("Humanoid.fvcharacter", Humanoid).Build();

        files.FindChanges("Humanoid.fvcharacter").Should().BeEmpty();
    }

    [Fact]
    public void ResetsAChangeToWhatTheFileExtends()
    {
        CharacterFilesTestsBuilder builder = new CharacterFilesTestsBuilder().WithFile("Humanoid.fvcharacter", Humanoid).WithFile("Protagonist.fvcharacter", Protagonist);
        CharacterFiles files = builder.Build();
        CharacterChange yaw = files.FindChanges("Protagonist.fvcharacter")[1];

        JsonObject reset = files.Reset("Protagonist.fvcharacter", yaw);
        builder.WithFile("Protagonist.fvcharacter", reset.ToJsonString());
        CharacterFile file = files.Read("Protagonist.fvcharacter");

        reset.ContainsKey("ik").Should().BeFalse();
        file.Ik.Look.Yaw.Should().Be(80);
        file.Parts.Keys.Should().Equal("Body", "Coat");
    }

    [Fact]
    public void NamesWithDotsAreOneStepOfAChange()
    {
        CharacterFiles files = new CharacterFilesTestsBuilder().WithFile("Humanoid.fvcharacter", Humanoid).WithFile("Hit.fvcharacter", """{ "extends": "Humanoid.fvcharacter", "impulses": { "Hit.Front": { "joints": [{ "joint": "spine_03" }] } } }""").Build();

        CharacterChange change = files.FindChanges("Hit.fvcharacter").Single();
        JsonObject reset = files.Reset("Hit.fvcharacter", change);

        change.Path.Should().Equal("impulses", "Hit.Front");
        reset.ContainsKey("impulses").Should().BeFalse();
    }

    [Fact]
    public void AFileThatExtendsItselfThrows()
    {
        CharacterFiles files = new CharacterFilesTestsBuilder().WithFile("A.fvcharacter", """{ "extends": "B.fvcharacter" }""").WithFile("B.fvcharacter", """{ "extends": "A.fvcharacter" }""").Build();

        Action read = () => files.Read("A.fvcharacter");

        read.Should().Throw<InvalidDataException>().WithMessage("*A.fvcharacter*");
    }

    [Fact]
    public void AFileWrittenByANewerEngineThrows()
    {
        CharacterFiles files = new CharacterFilesTestsBuilder().WithFile("New.fvcharacter", """{ "$format": 99 }""").Build();

        Action read = () => files.Read("New.fvcharacter");

        read.Should().Throw<InvalidDataException>().WithMessage("*newer*");
    }

    [Fact]
    public void AMissingFileThrows()
    {
        CharacterFiles files = new CharacterFilesTestsBuilder().WithFile("Orphan.fvcharacter", """{ "extends": "Gone.fvcharacter" }""").Build();

        Action read = () => files.Read("Orphan.fvcharacter");

        read.Should().Throw<FileNotFoundException>().WithMessage("*Gone.fvcharacter*");
    }

    [Fact]
    public void AnUnknownPropertyThrows()
    {
        CharacterFiles files = new CharacterFilesTestsBuilder().WithFile("Typo.fvcharacter", """{ "skeletn": "Humanoid.fvskeleton" }""").Build();

        Action read = () => files.Read("Typo.fvcharacter");

        read.Should().Throw<Exception>();
    }
}
