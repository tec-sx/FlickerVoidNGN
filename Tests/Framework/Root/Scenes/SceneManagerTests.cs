using System.Numerics;
using System.Text;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Tests.Scenes;

public class SceneManagerTests
{
    private const string Inn = """
        {
          "entities": [
            { "id": "00000000000000a2", "name": "Cellar Door", "parent": "00000000000000a1", "transform": { "position": [0, 0, 2] },
              "doorSwing": { "angle": 90, "locked": true }, "tags": ["Interactable.Door"] },
            { "id": "00000000000000a1", "name": "Inn", "transform": { "position": [10, 0, 0], "scale": [2, 2, 2] } },
            { "id": "00000000000000a3", "name": "Lamp", "parent": "00000000000000a1", "target": { "entity": "00000000000000a2" },
              "haunting": { "ghosts": 2 } },
            { "id": "00000000000000a4", "name": "Crate", "doorSwing": { "angle": 0 }, "haunting": { "ghosts": 0 } }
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

    private const string Street = """
        {
          "entities": [
            { "id": "00000000000000b1", "name": "Front Door", "template": "Door.slentity", "transform": { "position": [5, 0, 0] },
              "doorSwing": { "locked": true } },
            { "id": "00000000000000b2", "name": "Back Door", "template": "Door.slentity", "transform": { "position": [-5, 0, 0] } }
          ]
        }
        """;

    [Fact]
    public void LoadingMakesAnEntityForEveryEntryWithItsIdAndName()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();

        Scene scene = scenes.Load("Scenes/Inn.slscene");

        scene.Entities.Length.Should().Be(4);
        scene.IsLoaded.Should().BeTrue();
        builder.Entities.Count.Should().Be(4);
        Entity door = scene.Find(new EntityId(0xa2));
        builder.Names.GetName(door).Should().Be("Cellar Door");
        builder.Names.GetId(door).Should().Be(new EntityId(0xa2));
        scenes.Loaded.ToArray().Should().Equal(scene);
    }

    [Fact]
    public void EveryEntityHasAPlaceUnderItsParentEvenWhenWrittenBeforeIt()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();

        scenes.Load("Scenes/Inn.slscene");

        Entity inn = builder.Find(0xa1);
        Entity door = builder.Find(0xa2);
        Entity lamp = builder.Find(0xa3);
        Entity crate = builder.Find(0xa4);
        builder.Transforms.GetParent(door).Should().Be(inn);
        builder.Transforms.GetWorldPosition(door).Should().Be(new Vector3(10, 0, 4));
        builder.Transforms.GetParent(lamp).Should().Be(inn);
        builder.Transforms.GetWorldPosition(lamp).Should().Be(new Vector3(10, 0, 0));
        builder.Transforms.Has(crate).Should().BeTrue();
        builder.Transforms.GetParent(crate).IsNone.Should().BeTrue();
    }

    [Fact]
    public void EachKindReadsAllItsRowsInOneCallInTheKindsOrder()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();

        scenes.Load("Scenes/Inn.slscene");

        builder.Calls.Should().Equal("doorSwing.Read 2", "target.Read 1");
        builder.Swings.Get(builder.Find(0xa2)).Locked.Should().BeTrue();
        builder.EntityTags.Has(builder.Find(0xa2), builder.Tags.Get("Interactable.Door")).Should().BeTrue();
    }

    [Fact]
    public void AReferenceToAnotherEntityOfTheSceneResolves()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();

        scenes.Load("Scenes/Inn.slscene");

        builder.Targets.GetTarget(builder.Find(0xa3)).Should().Be(builder.Find(0xa2));
    }

    [Fact]
    public void AKindNobodyDeclaredIsSkippedWithOneWarningAndKept()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();

        Scene scene = scenes.Load("Scenes/Inn.slscene");

        builder.CountWarnings("haunting").Should().Be(1);
        scene.UnknownKinds.ToArray().Should().Equal("haunting");
    }

    [Fact]
    public void AKindTheGameLeavesOutIsKeptWithNoWarning()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        builder.Kinds.LeaveOut("haunting");
        SceneManager scenes = builder.Build();

        Scene scene = scenes.Load("Scenes/Inn.slscene");

        builder.CountWarnings("haunting").Should().Be(0);
        scene.UnknownKinds.ToArray().Should().Equal("haunting");
    }

    [Fact]
    public void ALeftOutKindIsKnownByName()
    {
        ComponentKinds kinds = new ComponentKinds();
        kinds.LeaveOut("meshLook");
        kinds.IsLeftOut("meshLook").Should().BeTrue();
        kinds.IsLeftOut("haunting").Should().BeFalse();
    }

    [Fact]
    public void ATagNobodyDeclaredIsAProblemAndTheSceneStillLoads()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        SceneManager scenes = builder.Build();

        Scene scene = scenes.Load("Scenes/Inn.slscene");

        scene.Entities.Length.Should().Be(4);
        builder.CountWarnings("Interactable.Door").Should().Be(1);
    }

    [Fact]
    public void ATagWrittenWithEscapesIsTheTagItNames()
    {
        const string escaped = """
            { "entities": [ { "id": "00000000000000b1", "tags": ["Interactable\u002EDoor", "Interactable.Door"] } ] }
            """;
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Escaped.slscene", escaped);
        SceneManager scenes = builder.Build();
        Tag door = builder.Tags.Declare("Interactable.Door");

        scenes.Load("Scenes/Escaped.slscene");

        builder.EntityTags.Has(builder.Find(0xb1), door).Should().BeTrue();
        builder.EntityTags.Get(builder.Find(0xb1)).Length.Should().Be(1);
        builder.CountWarnings("Interactable").Should().Be(0);
    }

    [Fact]
    public void APlacedTemplateGivesItsRootThePlacementsIdAndItsPartsCombinedIds()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder()
            .WithFile("Scenes/Street.slscene", Street)
            .WithFile("Door.slentity", Door);
        SceneManager scenes = builder.Build();

        Scene scene = scenes.Load("Scenes/Street.slscene");

        scene.Entities.Length.Should().Be(4);
        Entity front = builder.Find(0xb1);
        Entity frontHandle = builder.Names.Find(new EntityId(0xb1).Combine(new EntityId(2)));
        Entity backHandle = builder.Names.Find(new EntityId(0xb2).Combine(new EntityId(2)));
        builder.Names.GetName(front).Should().Be("Front Door");
        builder.Names.GetName(frontHandle).Should().Be("Handle");
        builder.Transforms.GetParent(frontHandle).Should().Be(front);
        builder.Transforms.GetWorldPosition(frontHandle).Should().Be(new Vector3(5.4f, 1, 0));
        builder.Transforms.GetWorldPosition(backHandle).Should().Be(new Vector3(-4.6f, 1, 0));
    }

    [Fact]
    public void APlacedCopyLaysItsValuesOverItsTemplates()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder()
            .WithFile("Scenes/Street.slscene", Street)
            .WithFile("Door.slentity", Door);
        SceneManager scenes = builder.Build();

        scenes.Load("Scenes/Street.slscene");

        SceneManagerTestsBuilder.Swing front = builder.Swings.Get(builder.Find(0xb1));
        SceneManagerTestsBuilder.Swing back = builder.Swings.Get(builder.Find(0xb2));
        front.Angle.Should().Be(90);
        front.Locked.Should().BeTrue();
        back.Angle.Should().Be(90);
        back.Locked.Should().BeFalse();
    }

    [Fact]
    public void AReferenceInsideATemplatePointsIntoTheSameCopy()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder()
            .WithFile("Scenes/Street.slscene", Street)
            .WithFile("Door.slentity", Door);
        SceneManager scenes = builder.Build();

        scenes.Load("Scenes/Street.slscene");

        Entity backHandle = builder.Names.Find(new EntityId(0xb2).Combine(new EntityId(2)));
        builder.Targets.GetTarget(backHandle).Should().Be(builder.Find(0xb2));
    }

    [Fact]
    public void ASpawnedCopyStandsAtItsPlaceUnderItsParent()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder()
            .WithFile("Scenes/Inn.slscene", Inn)
            .WithFile("Door.slentity", Door);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        Scene scene = scenes.Load("Scenes/Inn.slscene");
        EntityTemplate template = scenes.GetTemplate("Door.slentity");
        Transform place = Transform.Identity;
        place.Position = new Vector3(1, 0, 0);

        Entity root = scenes.Spawn(template, place, builder.Find(0xa1));

        builder.Transforms.GetParent(root).Should().Be(builder.Find(0xa1));
        builder.Transforms.GetWorldPosition(root).Should().Be(new Vector3(12, 0, 0));
        Entity handle = builder.Transforms.GetFirstChild(root);
        builder.Names.GetName(handle).Should().Be("Handle");
        builder.Targets.GetTarget(handle).Should().Be(root);
        scene.Entities.Length.Should().Be(6);
        builder.Names.GetId(root).IsNone.Should().BeFalse();
    }

    [Fact]
    public void SpawningManyCopiesReadsEachKindOnce()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Door.slentity", Door);
        SceneManager scenes = builder.Build();
        EntityTemplate template = scenes.GetTemplate("Door.slentity");
        Transform[] places = new Transform[100];
        for (int i = 0; i < places.Length; i++)
        {
            places[i] = Transform.Identity;
            places[i].Position = new Vector3(i, 0, 0);
        }

        Entity[] roots = new Entity[100];

        scenes.Spawn(template, places, roots);

        builder.Calls.Should().Equal("doorSwing.Read 100", "target.Read 100");
        builder.Transforms.GetWorldPosition(roots[42]).Should().Be(new Vector3(42, 0, 0));
        builder.Entities.Count.Should().Be(200);
        builder.Names.GetId(roots[0]).Should().NotBe(builder.Names.GetId(roots[1]));
    }

    [Fact]
    public void ASceneWhoseIdsAreLoadedAlreadyIsNotLoadedTwice()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        scenes.Load("Scenes/Inn.slscene");

        bool loaded = scenes.TryLoad("Scenes/Inn.slscene", out Scene? again, out string problem);

        loaded.Should().BeFalse();
        again.Should().BeNull();
        problem.Should().Contain("00000000000000a");
        builder.Entities.Count.Should().Be(4);
    }

    [Fact]
    public void AMissingOrBrokenFileIsAProblem()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Broken.slscene", "{ \"entities\": [ { ");
        SceneManager scenes = builder.Build();

        bool missing = scenes.TryLoad("Scenes/Gone.slscene", out Scene? none, out string missingProblem);
        bool broken = scenes.TryLoad("Scenes/Broken.slscene", out Scene? stillNone, out string brokenProblem);

        missing.Should().BeFalse();
        missingProblem.Should().Contain("Scenes/Gone.slscene");
        broken.Should().BeFalse();
        brokenProblem.Should().Contain("Scenes/Broken.slscene");
    }

    [Fact]
    public void UnloadingDestroysItsEntitiesAndTheSceneLoadsAgainAtOnce()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        Scene first = scenes.Load("Scenes/Inn.slscene");
        Entity oldDoor = first.Find(new EntityId(0xa2));

        scenes.Unload(first);
        Scene second = scenes.Load("Scenes/Inn.slscene");
        builder.EndFrame(scenes);

        first.IsLoaded.Should().BeFalse();
        builder.Entities.IsAlive(oldDoor).Should().BeFalse();
        Entity newDoor = second.Find(new EntityId(0xa2));
        newDoor.Should().NotBe(oldDoor);
        builder.Swings.Get(newDoor).Locked.Should().BeTrue();
        builder.Swings.Count.Should().Be(2);
        builder.Transforms.Count.Should().Be(4);
        scenes.Loaded.ToArray().Should().Equal(second);
    }

    [Fact]
    public void WhatHappenedIsListedAtTheFramesEndForTheNextFrame()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        Scene scene = scenes.Load("Scenes/Inn.slscene");
        int duringTheFrame = scenes.Events.Length;

        builder.EndFrame(scenes);
        SceneEvent[] next = scenes.Events.ToArray();
        builder.EndFrame(scenes);

        duringTheFrame.Should().Be(0);
        next.Length.Should().Be(1);
        next[0].Type.Should().Be(SceneEventType.Loaded);
        next[0].Scene.Should().Be(scene);
        scenes.Events.Length.Should().Be(0);
    }

    [Fact]
    public void PlayingActivatesTheRowsAndLaterLoadsActivateAtOnce()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder()
            .WithFile("Scenes/Inn.slscene", Inn)
            .WithFile("Scenes/Street.slscene", Street)
            .WithFile("Door.slentity", Door);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        scenes.Load("Scenes/Inn.slscene");
        builder.Calls.Clear();

        scenes.Play();
        scenes.Load("Scenes/Street.slscene");
        scenes.Stop();

        scenes.IsPlaying.Should().BeFalse();
        builder.Calls.Should().Equal(
            "doorSwing.Activate 2",
            "target.Activate 1",
            "doorSwing.Read 2",
            "target.Read 2",
            "doorSwing.Activate 2",
            "target.Activate 2",
            "target.Deactivate 3");
    }

    [Fact]
    public void AKindThatActivatesWhileEditingIsActivatedAsItsScenesLoadAndLeftActiveByPlayAndStop()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder()
            .WithFile("Scenes/Inn.slscene", Inn)
            .WithFile("Door.slentity", Door);
        builder.Tags.Declare("Interactable.Door");
        builder.Targets.ActivatesWhileEditing = true;
        SceneManager scenes = builder.Build();

        scenes.Load("Scenes/Inn.slscene");
        scenes.Play();
        scenes.Stop();

        builder.Calls.Should().Equal(
            "doorSwing.Read 2",
            "target.Read 1",
            "target.Activate 1",
            "doorSwing.Activate 2");
    }

    [Fact]
    public void TravelIsDoneAtTheFramesEndAndTakesTheTravellersToTheArrival()
    {
        string cellar = """
            {
              "entities": [
                { "id": "00000000000000c1", "name": "Cellar", "transform": { "position": [0, -3, 0] } },
                { "id": "00000000000000c2", "name": "Stairs Foot", "parent": "00000000000000c1", "transform": { "position": [4, 0, 0] },
                  "tags": ["Arrival.Stairs"] }
              ]
            }
            """;
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder()
            .WithFile("Scenes/Street.slscene", Street)
            .WithFile("Scenes/Cellar.slscene", cellar)
            .WithFile("Door.slentity", Door);
        Tag arrival = builder.Tags.Declare("Arrival.Stairs");
        SceneManager scenes = builder.Build();
        Scene street = scenes.Load("Scenes/Street.slscene");
        builder.EndFrame(scenes);
        Entity fox = builder.Find(0xb1);
        Entity handle = builder.Transforms.GetFirstChild(fox);
        scenes.SetTraveller(fox, true);

        scenes.Travel("Scenes/Cellar.slscene", arrival);
        bool stillThere = street.IsLoaded;
        builder.EndFrame(scenes);

        stillThere.Should().BeTrue();
        street.IsLoaded.Should().BeFalse();
        Scene now = scenes.Loaded[0];
        now.Path.Should().Be("Scenes/Cellar.slscene");
        builder.Entities.IsAlive(fox).Should().BeTrue();
        builder.Entities.IsAlive(handle).Should().BeTrue();
        builder.Entities.IsAlive(builder.Find(0xb2)).Should().BeFalse();
        now.Contains(fox).Should().BeTrue();
        now.Contains(handle).Should().BeTrue();
        builder.Transforms.GetWorldPosition(fox).Should().Be(new Vector3(4, -3, 0));
        builder.Transforms.GetWorldPosition(handle).Should().Be(new Vector3(4.4f, -2, 0));
        SceneEventType[] types = new SceneEventType[scenes.Events.Length];
        for (int i = 0; i < types.Length; i++)
        {
            types[i] = scenes.Events[i].Type;
        }

        types.Should().Equal(SceneEventType.Unloaded, SceneEventType.Loaded, SceneEventType.Travelled);
    }

    [Fact]
    public void SavingASceneWritesWhatLoadsTheSameAgain()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder()
            .WithFile("Scenes/Inn.slscene", Inn)
            .WithFile("Scenes/Street.slscene", Street)
            .WithFile("Door.slentity", Door);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        Scene inn = scenes.Load("Scenes/Inn.slscene");
        Scene street = scenes.Load("Scenes/Street.slscene");
        builder.Swings.Get(builder.Find(0xa4)).Angle = 30;

        scenes.Save(inn, "Scenes/InnCopy.slscene");
        scenes.Save(street, "Scenes/StreetCopy.slscene");

        SceneFile innCopy = ReadWritten(builder, "Scenes/InnCopy.slscene");
        innCopy.Count.Should().Be(4);
        int crate = innCopy.Find(new EntityId(0xa4));
        innCopy.GetRow(crate, "doorSwing").GetProperty("angle").GetSingle().Should().Be(30);
        innCopy.GetRow(crate, "haunting").GetProperty("ghosts").GetInt32().Should().Be(0);
        int door = innCopy.Find(new EntityId(0xa2));
        innCopy.Parents[door].Should().Be(new EntityId(0xa1));
        innCopy.Names[door].Should().Be("Cellar Door");
        innCopy.GetRow(door, "tags")[0].GetString().Should().Be("Interactable.Door");
        SceneFile streetCopy = ReadWritten(builder, "Scenes/StreetCopy.slscene");
        streetCopy.Count.Should().Be(2);
        int front = streetCopy.Find(new EntityId(0xb1));
        int back = streetCopy.Find(new EntityId(0xb2));
        streetCopy.Templates[front].Should().Be("Door.slentity");
        JsonElement frontSwing = streetCopy.GetRow(front, "doorSwing");
        frontSwing.GetProperty("locked").GetBoolean().Should().BeTrue();
        frontSwing.TryGetProperty("angle", out JsonElement _).Should().BeFalse();
        streetCopy.GetRow(back, "doorSwing").ValueKind.Should().Be(JsonValueKind.Undefined);
        streetCopy.GetRow(back, "target").ValueKind.Should().Be(JsonValueKind.Undefined);
    }

    [Fact]
    public void ASceneLoadedApartIsNoMainAndOnlyItsOwnerUnloadsIt()
    {
        string stage = """
            {
              "entities": [
                { "id": "00000000000000d1", "name": "Turntable", "doorSwing": { "angle": 10 } }
              ]
            }
            """;
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder()
            .WithFile("Scenes/Inn.slscene", Inn)
            .WithFile("Scenes/Street.slscene", Street)
            .WithFile("Scenes/Stage.slscene", stage)
            .WithFile("Door.slentity", Door);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        Scene apart = scenes.LoadApart("Scenes/Stage.slscene");
        Scene? mainWithOnlyApart = scenes.Main;
        Scene street = scenes.Load("Scenes/Street.slscene");
        Entity turntable = apart.Find(new EntityId(0xd1));
        scenes.Play();
        string[] activated = builder.Calls.ToArray();

        scenes.Travel("Scenes/Inn.slscene", Tag.None);
        builder.EndFrame(scenes);
        scenes.UnloadAll();
        builder.EndFrame(scenes);
        bool keptByAll = apart.IsLoaded && builder.Entities.IsAlive(turntable);
        scenes.Unload(apart);
        builder.EndFrame(scenes);

        apart.IsApart.Should().BeTrue();
        street.IsApart.Should().BeFalse();
        mainWithOnlyApart.Should().BeNull();
        activated.Should().Contain("doorSwing.Activate 3");
        keptByAll.Should().BeTrue();
        apart.IsLoaded.Should().BeFalse();
        builder.Entities.IsAlive(turntable).Should().BeFalse();
        scenes.Apart.Length.Should().Be(0);
        scenes.Loaded.Length.Should().Be(0);
    }

    [Fact]
    public void TheDestroyedEntitiesOfASceneApartLeaveIt()
    {
        string stage = """
            {
              "entities": [
                { "id": "00000000000000d1", "name": "Turntable" },
                { "id": "00000000000000d2", "name": "Fox", "parent": "00000000000000d1" }
              ]
            }
            """;
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Stage.slscene", stage);
        SceneManager scenes = builder.Build();
        Scene apart = scenes.LoadApart("Scenes/Stage.slscene");
        Entity fox = apart.Find(new EntityId(0xd2));

        builder.Entities.Destroy(fox);
        builder.EndFrame(scenes);

        apart.Entities.Length.Should().Be(1);
        apart.Contains(fox).Should().BeFalse();
        scenes.Apart.ToArray().Should().Equal(apart);
    }

    [Fact]
    public void ReadingOneRowAgainChangesThatEntityAloneWithoutLoadingTheScene()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        scenes.Load("Scenes/Inn.slscene");
        Entity door = builder.Find(0xa2);
        Entity crate = builder.Find(0xa4);
        builder.Calls.Clear();
        using JsonDocument row = JsonDocument.Parse("{ \"angle\": 45, \"locked\": false }");

        bool read = scenes.ReadAgain(door, "doorSwing", row.RootElement);

        read.Should().BeTrue();
        builder.Swings.Get(door).Angle.Should().Be(45);
        builder.Swings.Get(door).Locked.Should().BeFalse();
        builder.Swings.Get(crate).Angle.Should().Be(0);
        builder.Calls.Should().Equal("doorSwing.Read 1");
        builder.Entities.Count.Should().Be(4);
    }

    [Fact]
    public void ARowReadAgainWhilePlayingIsActivated()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        scenes.Load("Scenes/Inn.slscene");
        scenes.Play();
        builder.Calls.Clear();
        using JsonDocument row = JsonDocument.Parse("{ \"angle\": 45 }");

        scenes.ReadAgain(builder.Find(0xa2), "doorSwing", row.RootElement);

        builder.Calls.Should().Equal("doorSwing.Read 1", "doorSwing.Activate 1");
    }

    [Fact]
    public void ARowReadAgainResolvesItsReferencesAmongTheLoaded()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        scenes.Load("Scenes/Inn.slscene");
        Entity lamp = builder.Find(0xa3);
        using JsonDocument row = JsonDocument.Parse("{ \"entity\": \"00000000000000a4\" }");

        scenes.ReadAgain(lamp, "target", row.RootElement);

        builder.Targets.GetTarget(lamp).Should().Be(builder.Find(0xa4));
    }

    [Fact]
    public void ARowReadAgainIsGivenToAnEntityThatHadNone()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        scenes.Load("Scenes/Inn.slscene");
        Entity inn = builder.Find(0xa1);
        using JsonDocument row = JsonDocument.Parse("{ \"angle\": 10 }");

        scenes.ReadAgain(inn, "doorSwing", row.RootElement);

        builder.Swings.Has(inn).Should().BeTrue();
        builder.Swings.Get(inn).Angle.Should().Be(10);
    }

    [Fact]
    public void ARowOfAKindNobodyDeclaredOrOfAnEntityNoSceneHasIsNotReadAgain()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        scenes.Load("Scenes/Inn.slscene");
        Entity lamp = builder.Find(0xa3);
        Entity loose = builder.Entities.Create();
        using JsonDocument row = JsonDocument.Parse("{ \"ghosts\": 3 }");

        bool unknown = scenes.ReadAgain(lamp, "haunting", row.RootElement);
        bool outside = scenes.ReadAgain(loose, "doorSwing", row.RootElement);

        unknown.Should().BeFalse();
        outside.Should().BeFalse();
        builder.Swings.Has(loose).Should().BeFalse();
    }

    [Fact]
    public void AProblemInARowReadAgainNamesTheSceneAndTheEntity()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        scenes.Load("Scenes/Inn.slscene");
        Entity lamp = builder.Find(0xa3);
        using JsonDocument row = JsonDocument.Parse("{ \"entity\": \"00000000000000ff\" }");

        scenes.ReadAgain(lamp, "target", row.RootElement);

        builder.CountWarnings("Scenes/Inn.slscene: Lamp (00000000000000a3): its target is not loaded").Should().Be(1);
    }

    [Fact]
    public void ARowItsKindRefusedIsWrittenBackAsItWasRead()
    {
        string inn = Inn.Replace("{ \"angle\": 90, \"locked\": true }", "{ \"angle\": \"wide\", \"locked\": true }");
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        Scene scene = scenes.Load("Scenes/Inn.slscene");

        scenes.Save(scene, "Scenes/InnCopy.slscene");

        builder.Swings.Has(builder.Find(0xa2)).Should().BeFalse();
        SceneFile copy = ReadWritten(builder, "Scenes/InnCopy.slscene");
        int door = copy.Find(new EntityId(0xa2));
        copy.GetRow(door, "doorSwing").GetRawText().Should().Be("{\"angle\":\"wide\",\"locked\":true}");
    }

    [Fact]
    public void ARefusedRowIsNotActivatedAsItsSceneComesWhilePlaying()
    {
        string inn = Inn.Replace("{ \"angle\": 90, \"locked\": true }", "{ \"angle\": \"wide\" }");
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        scenes.Play();

        scenes.Load("Scenes/Inn.slscene");

        builder.Calls.Should().Equal("doorSwing.Read 2", "target.Read 1", "doorSwing.Activate 1", "target.Activate 1");
    }

    [Fact]
    public void ARefusedRowOfAPlacedCopyIsWrittenBackAsWhatDiffersFromItsTemplate()
    {
        string street = Street.Replace("{ \"locked\": true }", "{ \"locked\": \"yes\" }");
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder()
            .WithFile("Door.slentity", Door)
            .WithFile("Scenes/Street.slscene", street);
        SceneManager scenes = builder.Build();
        Scene scene = scenes.Load("Scenes/Street.slscene");

        scenes.Save(scene, "Scenes/StreetCopy.slscene");

        SceneFile copy = ReadWritten(builder, "Scenes/StreetCopy.slscene");
        int door = copy.Find(new EntityId(0xb1));
        copy.GetRow(door, "doorSwing").GetRawText().Should().Be("{\"locked\":\"yes\"}");
    }

    [Fact]
    public void ARefusedRowReadAgainRightIsWrittenOnceAsItIsNow()
    {
        string inn = Inn.Replace("{ \"angle\": 90, \"locked\": true }", "{ \"angle\": \"wide\" }");
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        Scene scene = scenes.Load("Scenes/Inn.slscene");
        Entity door = builder.Find(0xa2);
        using JsonDocument row = JsonDocument.Parse("{ \"angle\": 45, \"locked\": false }");

        scenes.ReadAgain(door, "doorSwing", row.RootElement);
        scenes.Save(scene, "Scenes/Right.slscene");
        builder.Swings.Remove(door);
        scenes.Save(scene, "Scenes/Removed.slscene");

        SceneFile right = ReadWritten(builder, "Scenes/Right.slscene");
        int at = right.Find(new EntityId(0xa2));
        right.GetRow(at, "doorSwing").GetProperty("angle").GetSingle().Should().Be(45);
        SceneFile removed = ReadWritten(builder, "Scenes/Removed.slscene");
        at = removed.Find(new EntityId(0xa2));
        removed.GetRow(at, "doorSwing").ValueKind.Should().Be(JsonValueKind.Undefined, "a row taken off on purpose does not come back");
    }

    [Fact]
    public void ARowReadAgainWrongIsKeptInPlaceOfTheOneItHad()
    {
        using SceneManagerTestsBuilder builder = new SceneManagerTestsBuilder().WithFile("Scenes/Inn.slscene", Inn);
        builder.Tags.Declare("Interactable.Door");
        SceneManager scenes = builder.Build();
        Scene scene = scenes.Load("Scenes/Inn.slscene");
        Entity door = builder.Find(0xa2);
        using (JsonDocument first = JsonDocument.Parse("{ \"angle\": \"wide\" }"))
        {
            scenes.ReadAgain(door, "doorSwing", first.RootElement);
        }

        using (JsonDocument second = JsonDocument.Parse("{ \"angle\": \"narrow\" }"))
        {
            scenes.ReadAgain(door, "doorSwing", second.RootElement);
        }

        scenes.Save(scene, "Scenes/InnCopy.slscene");

        SceneFile copy = ReadWritten(builder, "Scenes/InnCopy.slscene");
        int at = copy.Find(new EntityId(0xa2));
        copy.GetRow(at, "doorSwing").GetRawText().Should().Be("{\"angle\":\"narrow\"}");
    }

    private static SceneFile ReadWritten(SceneManagerTestsBuilder builder, string path)
    {
        byte[] bytes = builder.Resources.Resources.ReadBytes(path);
        return SceneFile.Read(bytes, path);
    }
}
