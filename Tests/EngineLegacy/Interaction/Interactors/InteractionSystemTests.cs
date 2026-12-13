using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Abilities.Activation;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Interaction.Interactors;
using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Interaction.Tests.Interactors;

public sealed class InteractionSystemTests : IDisposable
{
    private const string Lever = """
        {
          "type": "interactable",
          "id": "Interactable.Lever",
          "offers": [
            {
              "input": "Input.Use",
              "action": "Interaction.Action.Pull",
              "display": { "name": { "key": "Test.Pull", "text": "Pull" } },
              "effects": { "effects": [ { "$type": "fact", "fact": "World.Lever.Pulled", "value": 1 } ] }
            }
          ]
        }
        """;

    private const string Hero = """{ "name": "Hero", "components": { "transform": {}, "interactor": { "reach": 2 } } }""";

    private static readonly Tag Use = new("Input.Use");
    private static readonly Tag Pull = new("Interaction.Action.Pull");

    private readonly InteractionSystemTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void PressingTheOfferedInputDoesItsActionAndAppliesItsEffects()
    {
        _builder.WithFile("Lever.fvdata", Lever).Build();
        (Entity hero, Entity lever) = SpawnHeroAndLever(1);
        List<InteractionActionEvent> actions = _builder.Collect<InteractionActionEvent>();
        List<InteractionEndedEvent> ended = _builder.Collect<InteractionEndedEvent>();

        _builder.Send(new FocusCommand(hero, lever));
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));

        actions.Should().ContainSingle().Which.Should().Be(new InteractionActionEvent(hero, lever, Pull));
        ended.Should().ContainSingle().Which.End.Should().Be(InteractionEnd.Succeeded);
        _builder.Game.Facts.GetFact(new Tag("World.Lever.Pulled")).Should().Be(1);
    }

    [Fact]
    public void ListsTheFocusedOffersHeaviestFirstWithTheReasonsLockedOnesShow()
    {
        _builder.WithFile("Chest.fvdata", """
            {
              "type": "interactable",
              "offers": [
                { "input": "Input.Look", "action": "Interaction.Action.Look", "weight": 1 },
                { "input": "Input.Use", "action": "Interaction.Action.Open", "weight": 5,
                  "conditions": { "conditions": [ { "$type": "fact", "fact": "Has.Key" } ],
                                  "failurePresentation": "ShowLockedWithReason", "failureReason": { "key": "Test.NeedsAKey", "text": "Needs a key" } } },
                { "input": "Input.Steal", "action": "Interaction.Action.Steal",
                  "conditions": { "conditions": [ { "$type": "fact", "fact": "Is.Thief" } ] } }
              ]
            }
            """).Build();
        IReadOnlyList<Entity> spawned = _builder.Spawn(Hero + """, { "name": "Chest", "components": { "transform": {}, "interactable": { "definition": "Chest.fvdata" } } }""");
        _builder.Send(new FocusCommand(spawned[0], spawned[1]));

        IReadOnlyList<OfferView> offers = _builder.Game.Services.GetService<InteractionSystem>()!.GetOffers(spawned[0]);

        offers.Select(offer => offer.Input.Name).Should().Equal("Input.Use", "Input.Look");
        offers[0].Available.Should().BeFalse();
        offers[0].LockedReason.Text.Should().Be("Needs a key");
        offers[1].CanExecute.Should().BeTrue();
    }

    [Fact]
    public void AnOffersGameplayEventStartsTheInteractorsAbilityOnTheInteractable()
    {
        _builder.WithAbilities()
            .WithFile("Pull.fvdata", """{ "type": "ability", "id": "Ability.Pull", "triggers": [ "Event.Interact.Pull" ] }""")
            .WithFile("Hero.fvdata", """{ "type": "abilitySet", "abilities": [ { "ability": "Pull.fvdata" } ] }""")
            .WithFile("Lever.fvdata", """
                { "type": "interactable", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Pull",
                  "effects": { "effects": [ { "$type": "gameplayEvent", "event": "Event.Interact.Pull" } ] } } ] }
                """)
            .Build();
        string json = """
            { "name": "Hero", "components": { "transform": {}, "interactor": { "reach": 2 }, "abilities": { "sets": [ "Hero.fvdata" ] } } },
            { "name": "Lever", "components": { "transform": { "position": [1, 0, 0] }, "interactable": { "definition": "Lever.fvdata" } } }
            """;
        IReadOnlyList<Entity> spawned = _builder.Spawn(json);
        Entity hero = spawned[0];
        Entity lever = spawned[1];
        List<AbilityActivatedEvent> activated = _builder.Collect<AbilityActivatedEvent>();

        _builder.Send(new FocusCommand(hero, lever));
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));

        AbilityActivatedEvent pull = activated.Should().ContainSingle().Subject;
        pull.Owner.Should().Be(hero, "the interactor is the ability's owner");
        pull.Target.Should().Be(lever, "the interactable is what it acts on");
        pull.Event.Should().Be(new GameplayEvent(new Tag("Event.Interact.Pull"), hero, lever));
    }

    [Fact]
    public void AnInteractorMadeInCodeIsUsedOnceTheLifecycleStartsIt()
    {
        _builder.WithFile("Lever.fvdata", Lever).Build();
        string lever = """{ "name": "Lever", "components": { "transform": { "position": [1, 0, 0] }, "interactable": { "definition": "Lever.fvdata" } } }""";
        Entity target = _builder.Spawn(lever)[0];
        Entity hero = _builder.Game.World.Create(new Transform(), new Interactor { Reach = 2 });
        List<InteractionActionEvent> actions = _builder.Collect<InteractionActionEvent>();
        _builder.Send(new FocusCommand(hero, target));
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));
        int beforeStarting = actions.Count;

        _builder.Game.Lifecycle.Start(_builder.Game.World, hero);
        _builder.Send(new FocusCommand(hero, target));
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));

        beforeStarting.Should().Be(0, "an entity the lifecycle never started is not an interactor yet");
        actions.Should().ContainSingle().Which.Should().Be(new InteractionActionEvent(hero, target, Pull));
    }

    [Fact]
    public void AFocusGivenByACommandIsKeptWhileNothingIsNear()
    {
        _builder.WithFile("Lever.fvdata", Lever).Build();
        (Entity hero, Entity lever) = SpawnHeroAndLever(30);
        InteractionSystem interaction = _builder.Game.Services.GetService<InteractionSystem>()!;

        _builder.Send(new FocusCommand(hero, lever));
        _builder.Run(0.2f);

        interaction.GetInteractorState(hero).Should().Be(InteractorState.Idle);
        interaction.GetFocus(hero).Should().Be(lever, "a click on a far door walks the interactor there");
    }

    [Fact]
    public void ListsTheOffersOfAnInteractableItIsNotFocusedOn()
    {
        _builder.WithFile("Lever.fvdata", Lever).Build();
        (Entity hero, Entity lever) = SpawnHeroAndLever(1);

        IReadOnlyList<OfferView> offers = _builder.Game.Services.GetService<InteractionSystem>()!.GetOffers(hero, lever);
        IReadOnlyList<OfferView> focused = _builder.Game.Services.GetService<InteractionSystem>()!.GetOffers(hero);

        offers.Should().ContainSingle();
        focused.Should().BeEmpty();
    }

    [Fact]
    public void DoesNothingOutOfReach()
    {
        _builder.WithFile("Lever.fvdata", Lever).Build();
        (Entity hero, Entity lever) = SpawnHeroAndLever(5);
        List<InteractionStartedEvent> started = _builder.Collect<InteractionStartedEvent>();

        _builder.Send(new FocusCommand(hero, lever));
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));

        started.Should().BeEmpty();
    }

    [Theory]
    [InlineData(1.2f, true)]
    [InlineData(1.9f, true)]
    [InlineData(2.6f, false)]
    [InlineData(-2.5f, false)]
    public void ReachesWhatStandsAboveItsFeetUpToItsHeight(float height, bool reached)
    {
        _builder.WithFile("Lever.fvdata", Lever).Build();
        (Entity hero, Entity lever) = SpawnHeroAndLever(1.2f, height);
        List<InteractionStartedEvent> started = _builder.Collect<InteractionStartedEvent>();

        _builder.Send(new FocusCommand(hero, lever));
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));

        started.Count.Should().Be(reached ? 1 : 0, "a lever 1.2 m away at a door's or a button's height is within reach of a standing hero");
    }

    [Fact]
    public void AHoldCompletesAfterItsDurationAndFailsWhenReleasedEarly()
    {
        _builder.WithFile("Lever.fvdata", Lever.Replace("\"display\"", "\"gesture\": { \"mode\": \"Hold\", \"duration\": 1 }, \"display\"")).Build();
        (Entity hero, Entity lever) = SpawnHeroAndLever(1);
        List<InteractionEndedEvent> ended = _builder.Collect<InteractionEndedEvent>();
        _builder.Send(new FocusCommand(hero, lever));

        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));
        _builder.Run(0.5f);
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Released));
        _builder.Run(0.1f);
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));
        _builder.Run(1.1f);

        ended.Select(end => end.End).Should().Equal(InteractionEnd.Released, InteractionEnd.Succeeded);
    }

    [Fact]
    public void LosingFocusCancelsWhatIsUnderWay()
    {
        _builder.WithFile("Lever.fvdata", Lever.Replace("\"display\"", "\"gesture\": { \"mode\": \"Hold\", \"duration\": 1 }, \"display\"")).Build();
        (Entity hero, Entity lever) = SpawnHeroAndLever(1);
        List<InteractionEndedEvent> ended = _builder.Collect<InteractionEndedEvent>();
        _builder.Send(new FocusCommand(hero, lever));
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));

        _builder.Send(new FocusCommand(hero, Entity.Null));
        _builder.Run(0.1f);

        ended.Should().ContainSingle().Which.End.Should().Be(InteractionEnd.FocusLost);
        _builder.Game.World.Get<ActiveInteractable>(lever).State.Should().Be(InteractableState.Awake);
    }

    [Fact]
    public void CompletesOnceEveryOfferIsUsedUp()
    {
        _builder.WithFile("Lever.fvdata", Lever.Replace("\"display\"", "\"uses\": 1, \"display\"")).Build();
        (Entity hero, Entity lever) = SpawnHeroAndLever(1);
        List<InteractionActionEvent> actions = _builder.Collect<InteractionActionEvent>();
        _builder.Send(new FocusCommand(hero, lever));

        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));

        actions.Should().ContainSingle();
        _builder.Game.World.Get<ActiveInteractable>(lever).State.Should().Be(InteractableState.Completed);
    }

    [Fact]
    public void CoolsDownBetweenUses()
    {
        _builder.WithFile("Lever.fvdata", Lever.Replace("\"offers\"", "\"cooldown\": 1, \"offers\"")).Build();
        (Entity hero, Entity lever) = SpawnHeroAndLever(1);
        List<InteractionActionEvent> actions = _builder.Collect<InteractionActionEvent>();
        _builder.Send(new FocusCommand(hero, lever));

        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));
        _builder.Run(1.1f);
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));

        actions.Should().HaveCount(2);
    }

    [Fact]
    public void OnlyCompatibleInteractorsUseIt()
    {
        _builder.WithFile("Lever.fvdata", Lever.Replace("\"offers\"", "\"compatibleInteractors\": [ \"Interactor.Player\" ], \"offers\"")).Build();
        IReadOnlyList<Entity> spawned = _builder.Spawn("""
            { "name": "Cat", "components": { "transform": {}, "interactor": { "kind": "Interactor.Animal" } } },
            { "name": "Hero", "components": { "transform": {}, "interactor": { "kind": "Interactor.Player" } } },
            { "name": "Lever", "components": { "transform": { "position": [1, 0, 0] }, "interactable": { "definition": "Lever.fvdata" } } }
            """);
        List<InteractionActionEvent> actions = _builder.Collect<InteractionActionEvent>();

        foreach (Entity interactor in spawned.Take(2))
        {
            _builder.Send(new FocusCommand(interactor, spawned[2]));
            _builder.Send(new InteractionInput(interactor, Use, InputPhase.Pressed));
        }

        actions.Should().ContainSingle().Which.Interactor.Should().Be(spawned[1]);
    }

    [Fact]
    public void APressDoesTheHeaviestOfferForItsInputThatCanBeDone()
    {
        _builder.WithFile("Lever.fvdata", """
            {
              "type": "interactable",
              "offers": [
                { "input": "Input.Use", "action": "Interaction.Action.Pull" },
                { "input": "Input.Use", "action": "Interaction.Action.Oil", "weight": 2,
                  "conditions": { "conditions": [ { "$type": "fact", "fact": "Lever.Rusty" } ] } }
              ]
            }
            """).Build();
        (Entity hero, Entity lever) = SpawnHeroAndLever(1);
        List<InteractionActionEvent> actions = _builder.Collect<InteractionActionEvent>();
        _builder.Send(new FocusCommand(hero, lever));

        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));
        _builder.Game.Facts.SetFact(new Tag("Lever.Rusty"), 1);
        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));

        actions.Select(action => action.Action.Name).Should().Equal("Interaction.Action.Pull", "Interaction.Action.Oil");
    }

    [Fact]
    public void AUsePointIsReadFromAScene()
    {
        _builder.Build();
        string json = """
            { "name": "Button", "components": { "transform": {}, "usePoint": { "offset": [0, 1.1, 0], "face": [0, 0, -1], "twoSided": true, "span": 0.2, "stand": [0, 0, -0.5], "kind": "Interactable.Button" },
              "useSweep": { "pivot": [0.1, 0, 0], "radius": 0.9, "front": true } } }
            """;

        Entity button = _builder.Spawn(json)[0];

        UsePoint use = _builder.Game.World.Get<UsePoint>(button);
        use.Offset.Should().Be(new Vector3(0, 1.1f, 0));
        use.Face.Should().Be(new Vector3(0, 0, -1));
        use.TwoSided.Should().BeTrue();
        use.Span.Should().Be(0.2f);
        use.Stand.Should().Be(new Vector3(0, 0, -0.5f));
        use.Kind.Should().Be(InteractableKinds.Button);
        _builder.Game.World.Get<UseSweep>(button).Should().Be(new UseSweep { Pivot = new Vector3(0.1f, 0, 0), Radius = 0.9f, Front = true });
    }

    [Fact]
    public void AKindIsTheUsePointsThenTheDefinitions()
    {
        _builder.WithFile("Door.fvdata", """{ "type": "interactable", "id": "Interactable.Door.Cellar", "kind": "Interactable.Door", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Toggle" } ] }""")
            .Build();
        string json = """
            { "name": "Door", "components": { "transform": {}, "interactable": { "definition": "Door.fvdata" } } },
            { "name": "Button", "components": { "transform": {}, "interactable": { "definition": "Door.fvdata" }, "usePoint": { "kind": "Interactable.Button" } } },
            { "name": "Crate", "components": { "transform": {} } }
            """;
        IReadOnlyList<Entity> spawned = _builder.Spawn(json);
        Entity resting = _builder.Game.World.Create(new Transform(), new Interactable { Definition = "Door.fvdata" });
        InteractionSystem interaction = _builder.Game.Services.GetService<InteractionSystem>()!;

        interaction.GetKind(spawned[0]).Should().Be(InteractableKinds.Door);
        interaction.GetKind(spawned[1]).Should().Be(InteractableKinds.Button);
        interaction.GetKind(spawned[2]).IsValid.Should().BeFalse();
        interaction.GetKind(resting).Should().Be(InteractableKinds.Door, "the editor's level never plays, so its definitions are read as activation reads them");
    }

    [Fact]
    public void ATwoSidedUsePointWithoutAFaceIsReported()
    {
        _builder.Build();

        IReadOnlyList<string> faceless = _builder.Check("""{ "usePoint": { "twoSided": true } }""");
        IReadOnlyList<string> faced = _builder.Check("""{ "usePoint": { "twoSided": true, "face": [0, 0, 1] } }""");

        faceless.Should().ContainSingle().Which.Should().Be("Its use point is two-sided but has no face.");
        faced.Should().BeEmpty();
    }

    private (Entity Hero, Entity Lever) SpawnHeroAndLever(float distance, float height = 0)
    {
        string lever = $$"""{ "name": "Lever", "components": { "transform": { "position": [{{distance}}, {{height}}, 0] }, "interactable": { "definition": "Lever.fvdata" } } }""";
        IReadOnlyList<Entity> spawned = _builder.Spawn(Hero + ", " + lever);
        return (spawned[0], spawned[1]);
    }
}
