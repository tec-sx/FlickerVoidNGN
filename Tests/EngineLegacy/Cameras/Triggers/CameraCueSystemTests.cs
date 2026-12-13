using FlickerVoid.EngineLegacy.Cameras.Directing;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Cameras.Tests.Triggers;

public sealed class CameraCueSystemTests : IDisposable
{
    private readonly CameraCueSystemTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void EnteringTheAreaCutsToItsShot()
    {
        _builder.Build("""{ "shot": "Window" }""");

        _builder.WalkInto();

        _builder.Game.Director.Live.Should().Be(_builder.Window);
    }

    [Fact]
    public void ACueCanPushTheShotAndReturnOnLeaving()
    {
        _builder.Build("""{ "shot": "Window", "mode": "Push" }""");
        _builder.Game.Spawn("""
            { "name": "LeaveArea", "components": { "transform": { "position": [5, 0, 0] }, "triggerArea": { "size": [2, 2, 2] },
              "cameraCue": { "on": "Exit", "mode": "Return" } } }
            """);

        _builder.WalkInto();
        bool pushed = _builder.Game.Director.Live == _builder.Window;
        _builder.WalkOut();

        pushed.Should().BeTrue();
        _builder.Game.Director.Live.Should().Be(_builder.Room);
    }

    [Fact]
    public void ACueOnBothGoesBackToTheShotLiveBeforeOnLeaving()
    {
        _builder.Build("""{ "shot": "Window", "on": "Both" }""");

        _builder.WalkInto();
        bool entered = _builder.Game.Director.Live == _builder.Window;
        _builder.WalkOut();

        entered.Should().BeTrue();
        _builder.Game.Director.Live.Should().Be(_builder.Room);
    }

    [Fact]
    public void ACueOnBothThatPushesReturnsOnLeaving()
    {
        _builder.Build("""{ "shot": "Window", "mode": "Push", "on": "Both" }""");

        _builder.WalkInto();
        _builder.WalkOut();

        _builder.Game.Director.Live.Should().Be(_builder.Room);
        _builder.Game.Director.Stack.Should().BeEmpty();
    }

    [Fact]
    public void ACueOnBothCanLeaveToAnotherShotWithItsOwnTransition()
    {
        _builder.Build("""
            { "shot": "Window", "on": "Both", "exitShot": "Street", "exitTransition": { "kind": "Blend", "duration": 1 } }
            """);
        Arch.Core.Entity street = _builder.Game.SpawnShot("Street", 20);

        _builder.WalkInto();
        _builder.WalkOut();

        _builder.Game.Director.Live.Should().Be(street);
        _builder.Game.Director.IsTransitioning.Should().BeTrue();
    }

    [Fact]
    public void ACueOnBothLeavesOnlyWhenItFiredOnEntering()
    {
        _builder.Build("""{ "shot": "Window", "on": "Both", "when": [ { "fact": "Fact.Window", "value": 1 } ] }""");

        _builder.WalkInto();
        _builder.Game.Director.Switch(_builder.Window, ShotTransition.Cut);
        _builder.WalkOut();

        _builder.Game.Director.Live.Should().Be(_builder.Window);
    }

    [Fact]
    public void ACueCanPlayItsShotWithATransition()
    {
        _builder.Build("""{ "shot": "Window", "play": true, "transition": { "kind": "Blend", "duration": 0.5 } }""");

        _builder.WalkInto();
        _builder.Game.Run(2);

        _builder.Game.Director.Live.Should().Be(_builder.Window);
        _builder.Game.Director.GetTime(_builder.Window).Should().Be(1);
        _builder.Game.Extract().Cameras[0].Transform.Position.Z.Should().BeApproximately(4, 1e-3f);
    }

    [Fact]
    public void ACueFiresOnlyWhileItsFactsHold()
    {
        _builder.Build("""{ "shot": "Window", "when": [ { "fact": "Fact.Window", "value": 1 } ] }""");

        _builder.WalkInto();
        bool before = _builder.Game.Director.Live == _builder.Window;
        _builder.WalkOut();
        _builder.Game.Game.Facts.SetFact(new Tag("Fact.Window"), 1);
        _builder.WalkInto();

        before.Should().BeFalse();
        _builder.Game.Director.Live.Should().Be(_builder.Window);
    }

    [Fact]
    public void ACueThatFiresOnceFiresOnce()
    {
        _builder.Build("""{ "shot": "Window", "once": true }""");
        _builder.WalkInto();
        _builder.Game.Director.Switch(_builder.Room, ShotTransition.Cut);
        _builder.WalkOut();

        _builder.WalkInto();

        _builder.Game.Director.Live.Should().Be(_builder.Room);
    }

    [Fact]
    public void ACueCanShakeTheCamera()
    {
        _builder.Build("""{ "shakeStrength": 1, "shakeDuration": 1 }""");

        _builder.WalkInto();

        _builder.Game.Director.Live.Should().Be(_builder.Room);
        _builder.Game.Extract().Cameras[0].Transform.Position.Should().NotBe(System.Numerics.Vector3.Zero);
    }
}
