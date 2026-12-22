using System;
using System.Numerics;
using AwesomeAssertions;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Camera.Tests;

public sealed class CameraExtensionTests : IDisposable
{
    private const string Room = """
        {
          "entities": [
            { "id": "00000000000000c1", "name": "Street", "transform": { "position": [0, 5, 10] }, "camera": { }, "startCamera": { } },
            { "id": "00000000000000c2", "name": "Room", "transform": { "position": [0, 2, 3] }, "camera": { } },
            { "id": "00000000000000c3", "name": "Cellar", "transform": { "position": [0, -2, 0] }, "camera": { } },
            { "id": "00000000000000a1", "name": "Room Cue", "transform": { "position": [0, 1, 0] },
              "trigger": { "kind": "Area.Room", "activatedBy": "Role.Walker", "shape": { "box": [2, 1, 2] } },
              "cameraCue": { "camera": "00000000000000c2", "on": "both" } },
            { "id": "00000000000000a2", "name": "Cellar Cue", "transform": { "position": [20, 1, 0] },
              "trigger": { "kind": "Area.Room", "activatedBy": "Role.Walker", "shape": { "box": [2, 1, 2] } },
              "cameraCue": { "camera": "00000000000000c3", "switch": "push", "on": "both", "once": true,
                "when": [ { "type": "fact", "fact": "Found.Key" } ] } },
            { "id": "00000000000000b1", "name": "Walker", "transform": { "position": [10, 0.9, 0] }, "tags": [ "Role.Walker" ],
              "rigidBody": { "kind": "kinematic", "layer": "character", "shape": { "capsule": [0.3, 1.8] } } }
          ]
        }
        """;

    private const string Walker = "00000000000000b1";
    private const string Friend = "00000000000000b2";
    private static readonly Vector3 Inside = new Vector3(0, 0.9f, 0);
    private static readonly Vector3 Outside = new Vector3(10, 0.9f, 0);

    private readonly CameraExtensionTestsBuilder _builder = new CameraExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AGameWithoutPresentationReadsTheKindsEffectsAndNodesQuietly()
    {
        _builder.WithScene(Room).WithoutPresentation().Build();
        _builder.Run();

        _builder.Extension.Director.Should().BeNull();
        _builder.Apply("""{ "type": "switchCamera", "camera": "00000000000000c2" }""", Entity.None, Entity.None);
        _builder.Apply("""{ "type": "fadeScreen", "amount": 1 }""", Entity.None, Entity.None);
        _builder.CountWarnings().Should().Be(0);
    }

    [Fact]
    public void AnAreaSwitchesAsSomeoneEntersAndGoesBackAsTheLastLeaves()
    {
        _builder.WithScene(Room).Build();
        _builder.Run();

        _builder.Walk("00000000000000b1", new Vector3(0, 0.9f, 0));
        _builder.Run(0.1f);
        Entity inside = _builder.Director.Live;
        _builder.Walk("00000000000000b1", new Vector3(10, 0.9f, 0));
        _builder.Run(0.1f);

        inside.Should().Be(_builder.Find("00000000000000c2"));
        _builder.Director.Live.Should().Be(_builder.Find("00000000000000c1"));
    }

    [Fact]
    public void APushingCueWaitsForItsConditionsFiresOnceAndPopsOnTheWayOut()
    {
        _builder.WithScene(Room).Build();
        _builder.Run();

        _builder.Walk("00000000000000b1", new Vector3(20, 0.9f, 0));
        _builder.Run(0.1f);
        Entity without = _builder.Director.Live;
        _builder.Walk("00000000000000b1", new Vector3(10, 0.9f, 0));
        _builder.Run(0.1f);
        _builder.Game.Facts.Set(_builder.Tag("Found.Key"), FactValue.From(true));
        _builder.Walk("00000000000000b1", new Vector3(20, 0.9f, 0));
        _builder.Run(0.1f);
        int pushed = _builder.Director.Count;
        Entity with = _builder.Director.Live;
        _builder.Walk("00000000000000b1", new Vector3(10, 0.9f, 0));
        _builder.Run(0.1f);
        int popped = _builder.Director.Count;
        _builder.Walk("00000000000000b1", new Vector3(20, 0.9f, 0));
        _builder.Run(0.1f);

        without.Should().Be(_builder.Find("00000000000000c1"), "the key is not found yet");
        with.Should().Be(_builder.Find("00000000000000c3"));
        pushed.Should().Be(2);
        popped.Should().Be(1);
        _builder.Director.Live.Should().Be(_builder.Find("00000000000000c1"), "it fires once");
    }

    [Fact]
    public void ASaveKeepsWhichCuesFiredOnce()
    {
        _builder.WithScene(Room).Build();
        _builder.Run();
        _builder.Game.Facts.Set(_builder.Tag("Found.Key"), FactValue.From(true));
        _builder.Walk("00000000000000b1", new Vector3(20, 0.9f, 0));
        _builder.Run(0.1f);
        _builder.Walk("00000000000000b1", new Vector3(10, 0.9f, 0));
        _builder.Run(0.1f);
        _builder.Save();

        _builder.Load();
        _builder.Walk("00000000000000b1", new Vector3(20, 0.9f, 0));
        _builder.Run(0.1f);

        _builder.Director.Count.Should().Be(1);
    }

    [Fact]
    public void AWrongValueInsideACuesTransitionIsToldWithItsEntity()
    {
        string wrong = Room.Replace("\"camera\": \"00000000000000c2\", \"on\": \"both\"", "\"camera\": \"00000000000000c2\", \"exitTransition\": { \"type\": \"blend\", \"seconds\": -1 }");

        _builder.WithScene(wrong).Build();
        _builder.Run();

        _builder.LogText().Should().Contain("Room Cue (00000000000000a1): its cameraCue's exitTransition's seconds -1 is outside what it takes (from 0 to 60), so 0 is used.");
    }

    [Fact]
    public void TheEffectsSwitchPushPopAndFade()
    {
        _builder.WithScene(Room).Build();
        _builder.Run();

        _builder.Apply("""{ "type": "switchCamera", "camera": "00000000000000c2", "switch": "push" }""", Entity.None, Entity.None);
        _builder.Run();
        Entity pushed = _builder.Director.Live;
        _builder.Apply("""{ "type": "switchCamera", "switch": "pop", "transition": { "type": "blend", "seconds": 0.1 } }""", Entity.None, Entity.None);
        _builder.Apply("""{ "type": "fadeScreen", "amount": 1, "seconds": 0, "color": [0, 0, 1] }""", Entity.None, Entity.None);
        _builder.Run(0.2f);

        pushed.Should().Be(_builder.Find("00000000000000c2"));
        _builder.Director.Live.Should().Be(_builder.Find("00000000000000c1"));
        _builder.Director.Transition.Fade.Should().Be(1);
        _builder.Director.Transition.FadeColor.Should().Be(new Vector3(0, 0, 1));
    }

    [Fact]
    public void AnEffectWithoutItsCameraOrWithABadTransitionIsAProblemOfItsFile()
    {
        _builder.WithScene(Room).Build();

        Action noCamera = () => _builder.ReadEffect("""{ "type": "switchCamera" }""");
        Action badType = () => _builder.ReadEffect("""{ "type": "switchCamera", "camera": "00000000000000c2", "transition": { "type": "wipe" } }""");

        noCamera.Should().Throw<Exception>();
        badType.Should().Throw<Exception>().WithMessage("*wipe*");
    }

    [Fact]
    public void AFlowWaitsForItsSwitchToEnd()
    {
        string flow = """
            { "nodes": [
                { "type": "start", "id": "start" },
                { "type": "switchCamera", "id": "room", "camera": "00000000000000c2", "transition": { "type": "fade", "seconds": 0.2, "inSeconds": 0.2 } },
                { "type": "applyEffects", "id": "done", "effects": [ { "type": "setFact", "fact": "Found.Key" } ] }
              ],
              "links": [ { "from": "start", "to": "room" }, { "from": "room", "to": "done" } ] }
            """;
        _builder.WithScene(Room).WithFile("Flows/Room.slflow", flow).Build();
        _builder.Run();

        _builder.StartFlow("Flows/Room.slflow");
        _builder.Run(0.2f);
        bool early = _builder.Game.Facts.Get(_builder.Tag("Found.Key")).AsBool;
        _builder.Run(0.4f);

        early.Should().BeFalse();
        _builder.Game.Facts.Get(_builder.Tag("Found.Key")).AsBool.Should().BeTrue();
        _builder.Director.Live.Should().Be(_builder.Find("00000000000000c2"));
    }

    [Fact]
    public void TheCueAndStartCameraAreWrittenAsTheirFilesHoldThem()
    {
        _builder.WithScene(Room).Build();

        string cue = _builder.Write(_builder.Find("00000000000000a2"), "cameraCue");

        cue.Should().Contain("\"camera\":\"00000000000000c3\"").And.Contain("\"switch\":\"push\"").And.Contain("\"on\":\"both\"").And.Contain("\"once\":true");
        _builder.Write(_builder.Find("00000000000000c1"), "startCamera").Should().Be("{}");
    }

    [Theory]
    [InlineData("switch")]
    [InlineData("push")]
    public void ASaveMadeInsideAnAreaGoesBackAsItsVisitorLeavesAfterTheLoad(string type)
    {
        _builder.WithScene(WithRoomCue("\"switch\": \"" + type + "\", \"on\": \"both\"")).Build();
        _builder.Run();
        _builder.Walk(Walker, Inside);
        _builder.Run(0.1f);
        _builder.Save();
        int saved = _builder.Director.Count;

        _builder.Load();
        _builder.Run(0.1f);
        int loaded = _builder.Director.Count;
        Entity live = _builder.Director.Live;
        _builder.Walk(Walker, Outside);
        _builder.Run(0.1f);

        loaded.Should().Be(saved);
        live.Should().Be(_builder.Find("00000000000000c2"));
        _builder.Director.Live.Should().Be(_builder.Find("00000000000000c1"));
        _builder.Director.Count.Should().Be(1);
    }

    [Fact]
    public void ACueWhoseConditionsFailedAsItsVisitorEnteredStaysQuietAfterALoad()
    {
        _builder.WithScene(WithRoomCue("\"on\": \"both\", \"when\": [ { \"type\": \"fact\", \"fact\": \"Found.Key\" } ]")).Build();
        _builder.Run();
        _builder.Walk(Walker, Inside);
        _builder.Run(0.1f);
        _builder.Game.Facts.Set(_builder.Tag("Found.Key"), FactValue.From(true));
        _builder.Save();

        _builder.Load();
        _builder.Run(0.1f);

        _builder.Director.Live.Should().Be(_builder.Find("00000000000000c1"), "nobody entered since the key was found");
    }

    [Fact]
    public void ASecondVisitorNeitherFiresACueAgainNorUndoesItByLeavingFirst()
    {
        _builder.WithScene(WithRoomCue("\"switch\": \"push\", \"on\": \"both\"")).Build();
        _builder.Run();

        _builder.Walk(Walker, Inside);
        _builder.Run(0.1f);
        _builder.Walk(Friend, Inside);
        _builder.Run(0.1f);
        int both = _builder.Director.Count;
        _builder.Walk(Walker, Outside);
        _builder.Run(0.1f);
        int one = _builder.Director.Count;
        _builder.Walk(Friend, Outside);
        _builder.Run(0.1f);

        both.Should().Be(2);
        one.Should().Be(2);
        _builder.Director.Count.Should().Be(1);
        _builder.Director.Live.Should().Be(_builder.Find("00000000000000c1"));
    }

    [Fact]
    public void AnEnterAndALeaveInAFrameThatEndsPausedAreNotMissed()
    {
        _builder.WithScene(WithRoomCue("\"on\": \"both\"")).Build();
        _builder.Run();

        _builder.Walk(Walker, Inside);
        _builder.RunPausedFromTheNextStep(3);
        _builder.Run(0.1f);
        Entity inside = _builder.Director.Live;
        _builder.Walk(Walker, Outside);
        _builder.RunPausedFromTheNextStep(3);
        _builder.Run(0.1f);

        inside.Should().Be(_builder.Find("00000000000000c2"));
        _builder.Director.Live.Should().Be(_builder.Find("00000000000000c1"));
    }

    [Fact]
    public void AVisitorGoingFromOneAreaIntoTheNextInOneStepEndsOnTheNextsCamera()
    {
        _builder.WithScene(Room).Build();
        _builder.Run();
        _builder.Game.Facts.Set(_builder.Tag("Found.Key"), FactValue.From(true));
        _builder.Walk(Walker, Inside);
        _builder.Run(0.1f);

        _builder.Walk(Walker, new Vector3(20, 0.9f, 0));
        _builder.Run(0.1f);
        Entity next = _builder.Director.Live;
        _builder.Walk(Walker, Outside);
        _builder.Run(0.1f);

        next.Should().Be(_builder.Find("00000000000000c3"));
        _builder.Director.Live.Should().Be(_builder.Find("00000000000000c1"));
    }

    [Theory]
    [InlineData("switch", "switch")]
    [InlineData("switch", "push")]
    [InlineData("push", "switch")]
    [InlineData("push", "push")]
    public void WhereTwoAreasOverlapTheOneStillVisitedKeepsItsCamera(string first, string second)
    {
        string scene = WithRoomCue("\"switch\": \"" + first + "\", \"on\": \"both\"");
        scene = scene.Replace("\"position\": [20, 1, 0]", "\"position\": [3, 1, 0]");
        scene = scene.Replace("\"camera\": \"00000000000000c3\", \"switch\": \"push\"", "\"camera\": \"00000000000000c3\", \"switch\": \"" + second + "\"");
        _builder.WithScene(scene).Build();
        _builder.Game.Facts.Set(_builder.Tag("Found.Key"), FactValue.From(true));
        _builder.Run();

        _builder.Walk(Walker, Inside);
        _builder.Run(0.1f);
        _builder.Walk(Walker, new Vector3(1.5f, 0.9f, 0));
        _builder.Run(0.1f);
        Entity both = _builder.Director.Live;
        _builder.Walk(Walker, new Vector3(4, 0.9f, 0));
        _builder.Run(0.1f);
        Entity next = _builder.Director.Live;
        _builder.Walk(Walker, Outside);
        _builder.Run(0.1f);

        both.Should().Be(_builder.Find("00000000000000c3"));
        next.Should().Be(_builder.Find("00000000000000c3"), "the walker still stands in the second area");
        _builder.Director.Live.Should().Be(_builder.Find("00000000000000c1"));
        _builder.Director.Count.Should().Be(1);
    }

    [Theory]
    [InlineData("enter")]
    [InlineData("exit")]
    public void APushThatNothingPopsIsToldAndReadAsASwitch(string on)
    {
        _builder.WithScene(WithRoomCue("\"switch\": \"push\", \"on\": \"" + on + "\"")).Build();
        _builder.Run();

        for (int visit = 0; visit < 3; visit++)
        {
            _builder.Walk(Walker, Inside);
            _builder.Run(0.1f);
            _builder.Walk(Walker, Outside);
            _builder.Run(0.1f);
        }

        _builder.Director.Count.Should().Be(1);
        _builder.Director.Live.Should().Be(_builder.Find("00000000000000c2"));
        _builder.LogText().Should().Contain("Room Cue (00000000000000a1): its cameraCue pushes and never pops, as its on is \"" + on + "\" and not \"both\", so it switches.");
    }

    private static string WithRoomCue(string settings)
    {
        string cue = Room.Replace("\"camera\": \"00000000000000c2\", \"on\": \"both\"", "\"camera\": \"00000000000000c2\", " + settings);
        string friend = "{ \"id\": \"" + Friend + "\", \"name\": \"Friend\", \"transform\": { \"position\": [10, 0.9, 4] }, \"tags\": [ \"Role.Walker\" ], "
            + "\"rigidBody\": { \"kind\": \"kinematic\", \"layer\": \"character\", \"shape\": { \"capsule\": [0.3, 1.8] } } }";
        return cue.Replace("\"entities\": [", "\"entities\": [ " + friend + ",");
    }
}
