using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Interaction.Interactors;
using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Interaction.Tests.Tracing;

public sealed class InteractorTraceTests : IDisposable
{
    private static readonly Tag Use = new("Input.Use");
    private static readonly Tag Aim = new("Interactor.Mode.Aim");
    private static readonly Tag Cutscene = new("Interaction.Suppression.Cutscene");

    private readonly InteractorTraceTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void FocusesTheInteractableItsTraceMeetsAndLosesItWhenItTurnsAway()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        Entity hero = _builder.SpawnHero();
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2))[0];
        List<FocusChangedEvent> focus = _builder.Collect<FocusChangedEvent>();

        _builder.Run(0.2f);
        Entity found = _builder.Interaction.GetFocus(hero);
        Transform turned = new() { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI) };
        _builder.World.Set(hero, turned);
        _builder.Run(0.2f);

        found.Should().Be(lever);
        _builder.Interaction.GetFocus(hero).Should().Be(Entity.Null);
        focus.Should().Equal(new FocusChangedEvent(hero, lever), new FocusChangedEvent(hero, Entity.Null) { Previous = lever });
        _builder.World.Get<ActiveInteractable>(lever).Interactor.Should().Be(Entity.Null);
    }

    [Fact]
    public void ADetectionReadFromItsFileKeepsTheDefaultsTheFileLeavesOut()
    {
        _builder.Build();
        Entity hero = _builder.SpawnHero();

        InteractorDetection detection = _builder.Interaction.GetDetection(hero)!;

        detection.TraceRange.Should().Be(3, "the file gives it");
        detection.AlignmentAngle.Should().Be(30);
        detection.AlignmentWeight.Should().Be(1);
        detection.DistanceWeight.Should().Be(0.5f);
    }

    [Fact]
    public void DoesNotFocusWhatIsBeyondItsRange()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        Entity hero = _builder.SpawnHero();
        _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 4));

        _builder.Run(0.2f);

        _builder.Interaction.GetFocus(hero).Should().Be(Entity.Null);
    }

    [Fact]
    public void TheOcclusionTestKeepsWhatAWallHidesOutOfFocusUnlessTheInteractableSkipsIt()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever)
            .WithFile("Seen.fvdata", """{ "type": "interactable", "occlusion": "None", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use" } ] }""")
            .Build();
        Entity hero = _builder.SpawnHero();
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2.5f))[0];
        Entity wall = _builder.Spawn(PlayedInteraction.Wall(1.5f))[0];

        _builder.Run(0.2f);
        Entity hidden = _builder.Interaction.GetFocus(hero);
        _builder.World.Destroy(wall);
        _builder.Run(0.2f);

        hidden.Should().Be(Entity.Null);
        _builder.Interaction.GetFocus(hero).Should().Be(lever);
    }

    [Fact]
    public void ThroughAWallOnlyAnInteractableWithoutAnOcclusionTestIsFocused()
    {
        _builder.WithFile("Seen.fvdata", """{ "type": "interactable", "occlusion": "None", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use" } ] }""")
            .Build();
        Entity hero = _builder.SpawnHero();
        Entity seen = _builder.Spawn(PlayedInteraction.Box("Seen", "Seen.fvdata", z: 2.5f))[0];
        _builder.Spawn(PlayedInteraction.Wall(1.5f));

        _builder.Run(0.2f);

        _builder.Interaction.GetFocus(hero).Should().Be(seen);
    }

    [Fact]
    public void AHeavierInteractableWinsOverABetterAlignedOne()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever)
            .WithFile("Heavy.fvdata", """{ "type": "interactable", "detectionWeight": 3, "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use" } ] }""")
            .Build();
        Entity hero = _builder.SpawnHero();
        _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2, x: -0.35f));
        Entity heavy = _builder.Spawn(PlayedInteraction.Box("Heavy", "Heavy.fvdata", z: 2, x: 0.4f))[0];

        _builder.Run(0.2f);

        _builder.Interaction.GetFocus(hero).Should().Be(heavy);
    }

    [Fact]
    public void OfEqualWeightTheOneNearerTheLineOfSightWins()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        Entity hero = _builder.SpawnHero();
        Entity aligned = _builder.Spawn(PlayedInteraction.Box("Aligned", "Lever.fvdata", z: 2, x: -0.3f))[0];
        _builder.Spawn(PlayedInteraction.Box("Aside", "Lever.fvdata", z: 2, x: 0.42f));

        _builder.Run(0.2f);

        _builder.Interaction.GetFocus(hero).Should().Be(aligned);
    }

    [Fact]
    public void OnlyInteractablesOfItsChannelAreFound()
    {
        _builder.WithFile("Hidden.fvdata", """{ "type": "interactable", "channel": "Interaction.Channel.Scanner", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use" } ] }""")
            .Build();
        Entity hero = _builder.SpawnHero();
        _builder.Spawn(PlayedInteraction.Box("Hidden", "Hidden.fvdata", z: 2));

        _builder.Run(0.2f);

        _builder.Interaction.GetFocus(hero).Should().Be(Entity.Null);
    }

    [Fact]
    public void APushedModeTracesFartherAndBlendsIntoItsRangeOverItsBlendTime()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        Entity hero = _builder.SpawnHero();
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 5))[0];
        List<InteractorModeChangedEvent> modes = _builder.Collect<InteractorModeChangedEvent>();

        bool pushed = _builder.Interaction.PushMode(hero, Aim, priority: 1);
        _builder.Run(0.5f);
        float halfway = _builder.Interaction.GetDetection(hero)!.TraceRange;
        _builder.Run(0.6f);

        pushed.Should().BeTrue();
        modes.Should().ContainSingle().Which.Should().Be(new InteractorModeChangedEvent(hero, Aim, new Tag("Interactor.Mode.Default")));
        halfway.Should().BeApproximately(4.5f, 0.1f);
        _builder.Interaction.GetDetection(hero)!.TraceRange.Should().Be(6);
        _builder.Interaction.GetFocus(hero).Should().Be(lever);
        _builder.Interaction.RemoveMode(hero, Aim).Should().BeTrue();
        _builder.Interaction.GetActiveMode(hero).Should().Be(new Tag("Interactor.Mode.Default"));
        _builder.Interaction.PushMode(hero, new Tag("Interactor.Mode.Unknown")).Should().BeFalse();
    }

    [Fact]
    public void TheHighestPriorityModeTracesTheLatestPushedOfEquals()
    {
        _builder.WithFile("Hero.fvdata", """
            {
              "type": "interactor",
              "defaultMode": { "tag": "Interactor.Mode.Default" },
              "modes": [ { "tag": "Interactor.Mode.Aim" }, { "tag": "Interactor.Mode.Swim" } ]
            }
            """).Build();
        Entity hero = _builder.SpawnHero();
        Tag swim = new("Interactor.Mode.Swim");

        _builder.Interaction.PushMode(hero, Aim, priority: 2);
        _builder.Interaction.PushMode(hero, swim, priority: 1);
        Tag whileAiming = _builder.Interaction.GetActiveMode(hero);
        _builder.Interaction.PushMode(hero, swim, priority: 2);

        whileAiming.Should().Be(Aim);
        _builder.Interaction.GetActiveMode(hero).Should().Be(swim);
        _builder.Interaction.HasMode(hero, Aim).Should().BeTrue();
        _builder.Interaction.ClearModes(hero);
        _builder.Interaction.GetActiveMode(hero).Should().Be(new Tag("Interactor.Mode.Default"));
    }

    [Fact]
    public void ItIsIdleWithNothingNearAwakeNearAnInteractableAndPressesWhatItFocuses()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        Entity hero = _builder.SpawnHero();
        _builder.Run(0.1f);
        InteractorState alone = _builder.Interaction.GetInteractorState(hero);
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2))[0];
        List<InteractionActionEvent> actions = _builder.Collect<InteractionActionEvent>();

        _builder.Run(0.2f);
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));

        alone.Should().Be(InteractorState.Idle);
        _builder.Interaction.GetInteractorState(hero).Should().Be(InteractorState.Awake);
        actions.Should().ContainSingle().Which.Target.Should().Be(lever);
    }

    [Fact]
    public void ASuppressedInteractorCancelsWhatIsUnderWayAndReleasesItsFocusUntilEveryReasonIsGone()
    {
        _builder.WithFile("Crank.fvdata", """
            { "type": "interactable", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use", "gesture": { "mode": "Hold", "duration": 2 } } ] }
            """).Build();
        Entity hero = _builder.SpawnHero();
        Entity crank = _builder.Spawn(PlayedInteraction.Box("Crank", "Crank.fvdata", z: 2))[0];
        List<InteractionEndedEvent> ended = _builder.Collect<InteractionEndedEvent>();
        _builder.Run(0.2f);
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));
        _builder.Run(0.2f);
        InteractorState holding = _builder.Interaction.GetInteractorState(hero);

        _builder.Interaction.AddSuppression(hero, Cutscene);
        _builder.Run(0.2f);
        Entity suppressedFocus = _builder.Interaction.GetFocus(hero);
        _builder.Interaction.RemoveSuppression(hero, Cutscene);
        _builder.Run(0.2f);

        holding.Should().Be(InteractorState.Interacting);
        ended.Should().ContainSingle().Which.Should().Be(new InteractionEndedEvent(hero, crank, new Tag("Interaction.Action.Use"), InteractionEnd.Suppressed) { Reason = InteractionEnds.Suppressed });
        suppressedFocus.Should().Be(Entity.Null);
        _builder.Interaction.GetInteractorState(hero).Should().Be(InteractorState.Awake);
        _builder.Interaction.GetFocus(hero).Should().Be(crank);
    }

    [Fact]
    public void WalkingAwayFromWhatItHoldsCancelsIt()
    {
        _builder.WithFile("Crank.fvdata", """
            { "type": "interactable", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use", "gesture": { "mode": "Hold", "duration": 2 } } ] }
            """).Build();
        Entity hero = _builder.SpawnHero();
        _builder.Spawn(PlayedInteraction.Box("Crank", "Crank.fvdata", z: 2));
        List<InteractionEndedEvent> ended = _builder.Collect<InteractionEndedEvent>();
        _builder.Run(0.2f);
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));

        _builder.World.Set(hero, new Transform { Position = new Vector3(0, 0, -5) });
        _builder.Run(0.1f);

        ended.Should().ContainSingle().Which.End.Should().Be(InteractionEnd.OutOfReach);
        ended[0].Reason.Should().Be(InteractionEnds.WalkedAway);
    }

    [Fact]
    public void ScriptsCancelWithTheirOwnReason()
    {
        _builder.WithFile("Crank.fvdata", """
            { "type": "interactable", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use", "gesture": { "mode": "Hold", "duration": 2 } } ] }
            """).Build();
        Entity hero = _builder.SpawnHero();
        _builder.Spawn(PlayedInteraction.Box("Crank", "Crank.fvdata", z: 2));
        List<InteractionEndedEvent> ended = _builder.Collect<InteractionEndedEvent>();
        List<InteractionProgressEvent> progress = _builder.Collect<InteractionProgressEvent>();
        _builder.Run(0.2f);
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));
        _builder.Run(1);
        Tag scripted = new("Interaction.Cancel.Scripted");

        _builder.Interaction.CancelInteraction(hero, scripted);
        _builder.Game.Events.Dispatch();

        progress.Last().Progress.Should().BeApproximately(0.5f, 0.05f);
        ended.Should().ContainSingle().Which.Reason.Should().Be(scripted);
    }

    [Fact]
    public void DisablingTracingReleasesTheFocusAndEnablingItFindsItAgain()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        Entity hero = _builder.SpawnHero();
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2))[0];
        _builder.Run(0.2f);

        _builder.Interaction.DisableTracing(hero);
        _builder.Run(0.2f);
        Entity off = _builder.Interaction.GetFocus(hero);
        _builder.Interaction.EnableTracing(hero);
        _builder.Run(0.2f);

        off.Should().Be(Entity.Null);
        _builder.Interaction.GetFocus(hero).Should().Be(lever);
    }

    [Fact]
    public void TheTraceAndItsOcclusionTestPassThroughTheEntitiesItIgnores()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        _builder.Spawn(PlayedInteraction.Wall(1.5f));
        Entity hero = _builder.Spawn("""{ "name": "Hero", "components": { "transform": {}, "interactor": { "definition": "Hero.fvdata", "ignored": ["Wall"] } } }""")[0];
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2.5f))[0];

        _builder.Run(0.2f);

        _builder.Interaction.GetFocus(hero).Should().Be(lever, "the wall it ignores neither stops its trace nor hides the lever");
    }

    [Fact]
    public void SuppressingItWhileItInteractsStartsNothingNewUntilItIsFreed()
    {
        _builder.WithFile("Crank.fvdata", """
            { "type": "interactable", "offers": [
                { "input": "Input.Use", "action": "Interaction.Action.Use", "gesture": { "mode": "Hold", "duration": 2 } },
                { "input": "Input.Look", "action": "Interaction.Action.Examine", "gesture": { "mode": "Hover", "duration": 2 },
                  "conditions": { "conditions": [ { "$type": "fact", "fact": "Crank.Lit" } ] } } ] }
            """).Build();
        Entity hero = _builder.SpawnHero();
        _builder.Spawn(PlayedInteraction.Box("Crank", "Crank.fvdata", z: 2));
        _builder.Run(0.2f);
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));
        _builder.Run(0.2f);
        List<InteractionStartedEvent> started = _builder.Collect<InteractionStartedEvent>();

        // The crank lights as a cutscene starts, so a hover offer shows up just as the hold is cancelled.
        _builder.Game.Facts.SetFact(new Tag("Crank.Lit"), 1);
        _builder.Interaction.AddSuppression(hero, Cutscene);
        _builder.Run(0.2f);

        started.Should().BeEmpty();
        _builder.Interaction.GetInteractorState(hero).Should().Be(InteractorState.Suppressed);
        _builder.World.Has<InteractionCommit>(hero).Should().BeFalse();
    }

    [Fact]
    public void AnInteractableRemovedWhileItIsHeldEndsTheInteractionAndLeavesTheFocus()
    {
        _builder.WithFile("Crank.fvdata", """
            { "type": "interactable", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use", "gesture": { "mode": "Hold", "duration": 2 } } ] }
            """).Build();
        Entity hero = _builder.SpawnHero();
        Entity crank = _builder.Spawn(PlayedInteraction.Box("Crank", "Crank.fvdata", z: 2))[0];
        List<InteractionEndedEvent> ended = _builder.Collect<InteractionEndedEvent>();
        _builder.Run(0.2f);
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));
        _builder.Run(0.2f);

        _builder.Game.Lifecycle.Destroy(_builder.World, crank);
        _builder.Run(0.1f);

        ended.Should().ContainSingle().Which.Should().Be(new InteractionEndedEvent(hero, crank, new Tag("Interaction.Action.Use"), InteractionEnd.Removed) { Reason = InteractionEnds.OfferExpired });
        _builder.Interaction.GetFocus(hero).Should().Be(Entity.Null);
        _builder.Interaction.GetInteractorState(hero).Should().Be(InteractorState.Idle);
        _builder.World.Has<InteractionCommit>(hero).Should().BeFalse();
    }

    [Fact]
    public void ACameraTraceStartsLevelWithItsEyesAlongTheCamerasViewMovedByItsOffset()
    {
        _builder.WithFile("Hero.fvdata", """
            {
              "type": "interactor",
              "defaultMode": { "tag": "Interactor.Mode.Default",
                               "detection": { "traceOrigin": "Camera", "traceOffset": [1, 0, 0], "traceRange": 4, "traceRadius": 0.2, "tickInterval": 0.05 } }
            }
            """).WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        _builder.Spawn("""{ "name": "Camera", "components": { "transform": { "position": [0, 1.6, -3], "rotation": [0, 1, 0, 0] }, "camera": {} } }""");
        Entity hero = _builder.SpawnHero();
        _builder.World.Set(hero, new Transform { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI) });
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2, x: -1))[0];

        _builder.Run(0.2f);

        _builder.Interaction.GetFocus(hero).Should().Be(lever, "the camera looks along +z with its right to -x, whichever way the hero faces");
    }

    [Theory]
    [InlineData("""{ "type": "interactable", "occlusion": "Location", "focusIndicatorOffset": [1.5, 0, 0], "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use" } ] }""")]
    [InlineData("""{ "type": "interactable", "occlusion": "Socket", "occlusionSocket": "Handle", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use" } ] }""")]
    public void TheOcclusionTestLooksAtTheFocusPointOrTheSocketItsDefinitionNames(string definition)
    {
        _builder.WithFile("Lever.fvdata", definition).Build();
        Entity hero = _builder.SpawnHero();
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2))[0];
        _builder.Spawn("""{ "name": "Handle", "parent": "Lever", "components": { "transform": { "position": [1.5, 1.6, 2] } } }""");
        string post = """{ "name": "Post", "components": { "transform": { "position": [0.9, 1.6, 1.2] }, "staticBody": { "collider": { "type": "box", "size": [0.3, 0.5, 0.3] } } } }""";
        Entity blocker = _builder.Spawn(post)[0];

        _builder.Run(0.2f);
        Entity hidden = _builder.Interaction.GetFocus(hero);
        _builder.World.Destroy(blocker);
        _builder.Run(0.2f);

        hidden.Should().Be(Entity.Null, "the post stands between the eyes and the point to the lever's side, though not in the trace");
        _builder.Interaction.GetFocus(hero).Should().Be(lever);
    }

    [Fact]
    public void TheFocusIsKeptOverACandidateScoringUnderATenthBetter()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        Entity hero = _builder.SpawnHero();
        Entity focused = _builder.Spawn(PlayedInteraction.Box("Focused", "Lever.fvdata", z: 2, x: -0.3f))[0];
        _builder.Run(0.2f);
        Entity centred = _builder.Spawn(PlayedInteraction.Box("Centred", "Lever.fvdata", z: 2, x: 0.25f))[0];

        _builder.Run(0.2f);
        Entity kept = _builder.Interaction.GetFocus(hero);
        _builder.World.Set(hero, new Transform { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI) });
        _builder.Run(0.2f);
        _builder.World.Set(hero, new Transform());
        _builder.Run(0.2f);

        kept.Should().Be(focused);
        _builder.Interaction.GetFocus(hero).Should().Be(centred, "found together, the better aligned one wins");
    }
}
