using System.Numerics;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Tests.Scenes;

public class SceneSectionTests
{
    private const string Inn = """
        {
          "entities": [
            { "id": "00000000000000a1", "name": "Inn", "transform": { "position": [10, 0, 0] } },
            { "id": "00000000000000a2", "name": "Cellar Door", "parent": "00000000000000a1", "doorSwing": { "angle": 90, "locked": true },
              "tags": ["Interactable.Door"] },
            { "id": "00000000000000a3", "name": "Lamp", "parent": "00000000000000a1" },
            { "id": "00000000000000a4", "name": "Crate", "doorSwing": { "angle": 0 } }
          ]
        }
        """;

    private const string Door = """
        {
          "entities": [
            { "id": "0000000000000001", "name": "Door", "doorSwing": { "angle": 90, "locked": false } },
            { "id": "0000000000000002", "name": "Handle", "parent": "0000000000000001", "transform": { "position": [0.4, 1, 0] },
              "target": { "entity": "0000000000000001" } }
          ]
        }
        """;

    private const string Cellar = """
        {
          "entities": [
            { "id": "00000000000000c1", "name": "Stairs Foot", "transform": { "position": [4, -3, 0] }, "tags": ["Arrival.Stairs"] }
          ]
        }
        """;

    [Fact]
    public void ALoadedGameIsTheSceneAsAuthoredWithWhatChangedLaidOverIt()
    {
        using SceneManagerTestsBuilder builder = NewBuilder();
        SceneManager scenes = builder.Build();
        SaveManager saves = NewSaves(builder, scenes);
        scenes.Load("Scenes/Inn.slscene");
        Tag open = builder.Tags.Get("Status.Open");
        Entity door = builder.Find(0xa2);
        builder.Swings.Get(door).Locked = false;
        builder.EntityTags.Revoke(door, builder.Tags.Get("Interactable.Door"));
        builder.EntityTags.Grant(door, open);
        Transform moved = Transform.Identity;
        moved.Position = new Vector3(1, 2, 3);
        builder.Transforms.SetLocal(builder.Find(0xa3), moved);
        builder.Entities.Destroy(builder.Find(0xa4));
        Transform place = Transform.Identity;
        place.Position = new Vector3(7, 0, 0);
        EntityTemplate template = scenes.GetTemplate("Door.slentity");
        Entity spawned = scenes.Spawn(template, place, builder.Find(0xa1));
        EntityId spawnedId = builder.Names.GetId(spawned);
        EndFrame(builder, scenes, saves);
        saves.Write("Save1", SaveKindType.Manual);
        EndFrame(builder, scenes, saves);
        builder.Swings.Get(door).Locked = true;
        builder.Transforms.SetLocal(builder.Find(0xa3), Transform.Identity);
        scenes.Spawn(template, place, Entity.None);
        builder.Entities.Destroy(spawned);
        EndFrame(builder, scenes, saves);

        saves.Load("Save1", out string problem).Should().BeTrue();
        EndFrame(builder, scenes, saves);

        Scene scene = scenes.Loaded.ToArray().Should().ContainSingle().Subject;
        Entity newDoor = scene.Find(new EntityId(0xa2));
        newDoor.Should().NotBe(door);
        builder.Swings.Get(newDoor).Locked.Should().BeFalse();
        builder.EntityTags.Has(newDoor, open).Should().BeTrue();
        builder.EntityTags.Has(newDoor, builder.Tags.Get("Interactable.Door")).Should().BeFalse();
        builder.Transforms.GetLocal(scene.Find(new EntityId(0xa3))).Position.Should().Be(new Vector3(1, 2, 3));
        scene.Find(new EntityId(0xa4)).IsNone.Should().BeTrue();
        builder.Swings.Count.Should().Be(2);
        Entity again = scene.Find(spawnedId);
        again.IsNone.Should().BeFalse();
        builder.Transforms.GetWorldPosition(again).Should().Be(new Vector3(17, 0, 0));
        Entity handle = builder.Transforms.GetFirstChild(again);
        builder.Targets.GetTarget(handle).Should().Be(again);
        scene.Entities.Length.Should().Be(5);
        builder.Entities.Count.Should().Be(5);
    }

    [Fact]
    public void ATravellerFromAnotherSceneIsKeptWhole()
    {
        using SceneManagerTestsBuilder builder = NewBuilder();
        Tag arrival = builder.Tags.Get("Arrival.Stairs");
        SceneManager scenes = builder.Build();
        SaveManager saves = NewSaves(builder, scenes);
        scenes.Load("Scenes/Inn.slscene");
        Entity fox = builder.Find(0xa4);
        scenes.SetTraveller(fox, true);
        scenes.Travel("Scenes/Cellar.slscene", arrival);
        EndFrame(builder, scenes, saves);
        builder.Swings.Get(fox).Angle = 45;
        saves.Write("Save1", SaveKindType.Manual);
        EndFrame(builder, scenes, saves);
        scenes.UnloadAll();
        scenes.Load("Scenes/Inn.slscene");
        EndFrame(builder, scenes, saves);

        saves.Load("Save1", out string problem);
        EndFrame(builder, scenes, saves);

        Scene scene = scenes.Main!;
        scene.Path.Should().Be("Scenes/Cellar.slscene");
        Entity foxAgain = scene.Find(new EntityId(0xa4));
        foxAgain.IsNone.Should().BeFalse();
        builder.Names.GetName(foxAgain).Should().Be("Crate");
        builder.Swings.Get(foxAgain).Angle.Should().Be(45);
        builder.Transforms.GetWorldPosition(foxAgain).Should().Be(new Vector3(4, -3, 0));
        scenes.IsTraveller(foxAgain).Should().BeTrue();
        builder.Entities.Count.Should().Be(2);
    }

    [Fact]
    public void LoadingWhilePlayingActivatesTheLoadedScene()
    {
        using SceneManagerTestsBuilder builder = NewBuilder();
        SceneManager scenes = builder.Build();
        SaveManager saves = NewSaves(builder, scenes);
        scenes.Load("Scenes/Inn.slscene");
        scenes.Play();
        saves.Write("Save1", SaveKindType.Manual);
        EndFrame(builder, scenes, saves);
        builder.Calls.Clear();

        saves.Load("Save1", out string problem);
        EndFrame(builder, scenes, saves);

        builder.Calls.Should().Contain("doorSwing.Activate 2");
    }

    [Fact]
    public void ASaveNeitherKeepsNorTakesAwayASceneLoadedApart()
    {
        using SceneManagerTestsBuilder builder = NewBuilder();
        builder.WithFile("Scenes/Stage.slscene", """
            { "entities": [ { "id": "00000000000000d1", "name": "Turntable", "doorSwing": { "angle": 10 } } ] }
            """);
        SceneManager scenes = builder.Build();
        SaveManager saves = NewSaves(builder, scenes);
        Scene apart = scenes.LoadApart("Scenes/Stage.slscene");
        scenes.Load("Scenes/Inn.slscene");
        Entity turntable = apart.Find(new EntityId(0xd1));
        EndFrame(builder, scenes, saves);
        saves.Write("Save1", SaveKindType.Manual);
        EndFrame(builder, scenes, saves);
        builder.Swings.Get(turntable).Angle = 80;

        saves.Load("Save1", out string problem).Should().BeTrue();
        EndFrame(builder, scenes, saves);

        apart.IsLoaded.Should().BeTrue();
        builder.Entities.IsAlive(turntable).Should().BeTrue();
        builder.Swings.Get(turntable).Angle.Should().Be(80);
        scenes.Loaded.ToArray().Should().ContainSingle().Which.Path.Should().Be("Scenes/Inn.slscene");
        scenes.Apart.ToArray().Should().Equal(apart);
    }

    private static SceneManagerTestsBuilder NewBuilder()
    {
        SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder()
            .WithFile("Scenes/Inn.slscene", Inn)
            .WithFile("Scenes/Cellar.slscene", Cellar)
            .WithFile("Door.slentity", Door);
        builder.Tags.Declare("Interactable.Door");
        builder.Tags.Declare("Status.Open");
        builder.Tags.Declare("Arrival.Stairs");
        return builder;
    }

    private static SaveManager NewSaves(SceneManagerTestsBuilder builder, SceneManager scenes)
    {
        MemoryFileSource folder = new MemoryFileSource("saves");
        SaveManager saves = new SaveManager(folder, builder.Tags, builder.Resources.Log.Category("Saves"));
        saves.Register(new SceneSection(scenes));
        return saves;
    }

    private static void EndFrame(SceneManagerTestsBuilder builder, SceneManager scenes, SaveManager saves)
    {
        saves.Update();
        builder.EndFrame(scenes);
    }

    [Fact]
    public void ATravellerBackInTheSceneThatHoldsItIsSavedAndLoadedOnce()
    {
        using SceneManagerTestsBuilder builder = NewBuilder();
        SceneManager scenes = builder.Build();
        SaveManager saves = NewSaves(builder, scenes);
        scenes.Load("Scenes/Inn.slscene");
        Entity fox = builder.Find(0xa4);
        scenes.SetTraveller(fox, true);
        scenes.Travel("Scenes/Cellar.slscene", Tag.None);
        EndFrame(builder, scenes, saves);
        scenes.Travel("Scenes/Inn.slscene", Tag.None);
        EndFrame(builder, scenes, saves);
        builder.Swings.Get(fox).Angle = 45;
        saves.Write("With", SaveKindType.Manual);
        EndFrame(builder, scenes, saves);
        builder.Entities.Destroy(fox);
        EndFrame(builder, scenes, saves);
        saves.Write("Without", SaveKindType.Manual);
        EndFrame(builder, scenes, saves);

        saves.Load("With", out string problem);
        EndFrame(builder, scenes, saves);
        int with = scenes.Main!.Entities.Length;
        float angle = builder.Swings.Get(builder.Find(0xa4)).Angle;
        saves.Load("Without", out problem);
        EndFrame(builder, scenes, saves);

        with.Should().Be(4);
        angle.Should().Be(45);
        scenes.Main!.Entities.Length.Should().Be(3);
        builder.Find(0xa4).IsNone.Should().BeTrue("it was destroyed after it came back");
    }

    [Fact]
    public void ASaveOfASceneOrTemplateTheGameNoLongerHasIsRefusedWithTheWorldAsItIs()
    {
        using SceneManagerTestsBuilder builder = NewBuilder();
        SceneManager scenes = builder.Build();
        SaveManager saves = NewSaves(builder, scenes);
        scenes.Load("Scenes/Inn.slscene");
        EntityTemplate template = scenes.GetTemplate("Door.slentity");
        scenes.Spawn(template, Transform.Identity, Entity.None);
        saves.Write("Save1", SaveKindType.Manual);
        EndFrame(builder, scenes, saves);
        scenes.UnloadAll();
        EndFrame(builder, scenes, saves);
        Scene cellar = scenes.Load("Scenes/Cellar.slscene");
        builder.Resources.Files.Delete("Door.slentity");
        builder.Resources.Resources.Unload("Door.slentity");
        bool withoutTemplate = saves.Load("Save1", out string templateProblem);
        builder.Resources.Files.Delete("Scenes/Inn.slscene");
        builder.Resources.Resources.Unload("Scenes/Inn.slscene");
        bool withoutScene = saves.Load("Save1", out string sceneProblem);
        EndFrame(builder, scenes, saves);

        withoutTemplate.Should().BeFalse();
        templateProblem.Should().Contain("Door.slentity");
        withoutScene.Should().BeFalse();
        sceneProblem.Should().Contain("Scenes/Inn.slscene");
        scenes.Main.Should().BeSameAs(cellar);
    }
}
