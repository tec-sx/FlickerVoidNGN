using System.Numerics;

using Arch.Core;

using FlickerVoid.Engine.Gameplay.Tags;
using FlickerVoid.Engine.Interaction.Interactables;
using FlickerVoid.Engine.Interaction.Interactors;
using FlickerVoid.Engine.Platform.Input;
using FlickerVoid.Engine.Rendering.Outlines;
using FlickerVoid.Engine.Runtime.Components;

namespace FlickerVoid.Engine.Interaction.Tests.Interactables;

public sealed class InteractableStateTests : IDisposable
{
    private static readonly Tag Use = new("Input.Use");

    private readonly InteractableStateTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Theory]
    [InlineData(InteractableState.Awake, InteractableState.Interacting, true)]
    [InlineData(InteractableState.Paused, InteractableState.Interacting, true)]
    [InlineData(InteractableState.Cooldown, InteractableState.Interacting, false)]
    [InlineData(InteractableState.Interacting, InteractableState.Paused, true)]
    [InlineData(InteractableState.Awake, InteractableState.Paused, false)]
    [InlineData(InteractableState.Interacting, InteractableState.Cooldown, true)]
    [InlineData(InteractableState.Idle, InteractableState.Completed, false)]
    [InlineData(InteractableState.Completed, InteractableState.Awake, false)]
    [InlineData(InteractableState.Awake, InteractableState.Awake, false)]
    [InlineData(InteractableState.Cooldown, InteractableState.Idle, true)]
    [InlineData(InteractableState.Interacting, InteractableState.Suppressed, true)]
    public void StatesChangeOnlyAsTheRulesAllow(InteractableState from, InteractableState to, bool allowed)
    {
        InteractableStates.IsTransitionAllowed(from, to).Should().Be(allowed);
    }

    [Fact]
    public void ItWakesWhileAnInteractorIsNearAndItsEntityOwnsTheStatesTag()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 30))[0];
        Entity hero = _builder.SpawnHero();
        _builder.Run(0.1f);
        InteractableState far = _builder.Interaction.GetInteractableState(lever);

        _builder.World.Set(hero, new Transform { Position = new Vector3(0, 0, 25) });
        _builder.Run(0.1f);

        far.Should().Be(InteractableState.Idle);
        _builder.Interaction.GetInteractableState(lever).Should().Be(InteractableState.Awake);
        _builder.World.Get<OwnedTags>(lever).Tags.Should().Equal(new Tag("Interaction.State.Awake"));
    }

    [Fact]
    public void ADependencyStaysSuppressedUntilWhatItDependsOnIsCompleted()
    {
        _builder.WithFile("Once.fvdata", """{ "type": "interactable", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use", "uses": 1 } ] }""")
            .WithFile("Lever.fvdata", PlayedInteraction.Lever)
            .Build();
        Entity hero = _builder.SpawnHero();
        Entity door = _builder.Spawn(PlayedInteraction.Box("Door", "Lever.fvdata", z: 2, x: 3))[0];
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Once.fvdata", z: 2, extra: """, "interactable": { "definition": "Once.fvdata", "dependencies": ["Door"] } """))[0];
        _builder.Run(0.2f);
        InteractableState before = _builder.Interaction.GetInteractableState(door);

        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));
        _builder.Run(0.1f);

        before.Should().Be(InteractableState.Suppressed);
        _builder.Interaction.GetInteractableState(lever).Should().Be(InteractableState.Completed);
        _builder.Interaction.GetInteractableState(door).Should().Be(InteractableState.Awake);
    }

    [Fact]
    public void ASuppressedInteractableCanNotBeFocusedUntilEveryReasonIsGone()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        Entity hero = _builder.SpawnHero();
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2))[0];
        Tag menu = new("Interaction.Suppression.Menu");
        Tag cutscene = new("Interaction.Suppression.Cutscene");

        _builder.Interaction.AddSuppression(lever, menu);
        _builder.Interaction.AddSuppression(lever, cutscene);
        _builder.Run(0.2f);
        Entity suppressed = _builder.Interaction.GetFocus(hero);
        _builder.Interaction.RemoveSuppression(lever, menu);
        InteractableState oneLeft = _builder.Interaction.GetInteractableState(lever);
        _builder.Interaction.RemoveSuppression(lever, cutscene);
        _builder.Run(0.2f);

        suppressed.Should().Be(Entity.Null);
        oneLeft.Should().Be(InteractableState.Suppressed);
        _builder.Interaction.GetFocus(hero).Should().Be(lever);
    }

    [Fact]
    public void TheOffersAreSentAgainWhenAFactTheirConditionsReadChanges()
    {
        _builder.WithFile("Chest.fvdata", """
            {
              "type": "interactable",
              "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Open",
                            "conditions": { "conditions": [ { "$type": "fact", "fact": "Has.Key" } ], "failurePresentation": "ShowLocked" } } ]
            }
            """).Build();
        Entity hero = _builder.SpawnHero();
        _builder.Spawn(PlayedInteraction.Box("Chest", "Chest.fvdata", z: 2));
        _builder.Run(0.2f);
        bool before = _builder.Interaction.GetOffers(hero)[0].Available;
        List<OffersChangedEvent> changed = _builder.Collect<OffersChangedEvent>();

        _builder.Game.Facts.SetFact(new Tag("Has.Key"), 1);
        _builder.Run(0.05f);

        before.Should().BeFalse();
        changed.Should().NotBeEmpty();
        _builder.Interaction.GetOffers(hero)[0].Available.Should().BeTrue();
    }

    [Fact]
    public void AnInteractorNeverHasTheActionsItsDefinitionBlocks()
    {
        _builder.WithFile("Hero.fvdata", """
            { "type": "interactor", "blockedActions": ["Interaction.Action.Use"], "defaultMode": { "tag": "Interactor.Mode.Default" } }
            """).WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        Entity hero = _builder.SpawnHero();
        _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2));
        List<InteractionActionEvent> actions = _builder.Collect<InteractionActionEvent>();
        _builder.Run(0.2f);

        _builder.Send(new InteractionInput(hero, Use, InputPhase.Pressed));

        _builder.Interaction.GetFocus(hero).Should().NotBe(Entity.Null);
        _builder.Interaction.GetOffers(hero).Should().BeEmpty("an offer that can't be done is hidden unless its conditions say to show it locked");
        actions.Should().BeEmpty();
    }

    [Fact]
    public void GrantedTagsAreOwnedByTheInteractorAndRefreshTheOffers()
    {
        _builder.WithFile("Hero.fvdata", """
            { "type": "interactor", "grantedTags": ["Trait.Strong"], "defaultMode": { "tag": "Interactor.Mode.Default" } }
            """).WithFile("Gate.fvdata", """
            {
              "type": "interactable",
              "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Open",
                            "conditions": { "conditions": [ { "$type": "interactorTags", "required": ["Trait.Strong", "Trait.Tall"], "requireAll": true } ], "failurePresentation": "ShowLocked" } } ]
            }
            """).Build();
        Entity hero = _builder.SpawnHero();
        _builder.Spawn(PlayedInteraction.Box("Gate", "Gate.fvdata", z: 2));
        _builder.Run(0.2f);
        bool before = _builder.Interaction.GetOffers(hero)[0].Available;

        _builder.Interaction.GrantTag(hero, new Tag("Trait.Tall"));

        before.Should().BeFalse();
        _builder.Interaction.GetOffers(hero)[0].Available.Should().BeTrue();
        _builder.World.Get<OwnedTags>(hero).Tags.Should().Contain([new Tag("Trait.Strong"), new Tag("Trait.Tall")]);
    }

    [Fact]
    public void AHoverOfferStartsOnFocusWithoutAKey()
    {
        _builder.WithFile("Plate.fvdata", """
            { "type": "interactable", "offers": [ { "input": "Input.Look", "action": "Interaction.Action.Examine", "gesture": { "mode": "Automatic" } } ] }
            """).Build();
        _builder.SpawnHero();
        Entity plate = _builder.Spawn(PlayedInteraction.Box("Plate", "Plate.fvdata", z: 2))[0];
        List<InteractionActionEvent> actions = _builder.Collect<InteractionActionEvent>();

        _builder.Run(0.2f);

        actions.Should().ContainSingle().Which.Target.Should().Be(plate);
    }

    [Fact]
    public void AFocusHighlightOutlinesTheFocusAndTakesItOffWhenTheFocusMoves()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        Entity hero = _builder.SpawnHero();
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2, extra: """, "focusHighlight": { "setup": { "color": [1, 0, 0], "priority": 4 } } """))[0];

        _builder.Run(0.2f);
        Outline focused = _builder.World.Get<Outline>(lever);
        _builder.World.Set(hero, new Transform { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI) });
        _builder.Run(0.2f);

        focused.Color.Should().Be(new Vector3(1, 0, 0));
        _builder.World.Has<Outline>(lever).Should().BeFalse();
    }

    [Fact]
    public void TheFocusPointIsTheTopOfItsBoxMovedByItsOffset()
    {
        _builder.WithFile("Sign.fvdata", """
            { "type": "interactable", "focusIndicatorAnchor": "Top", "focusIndicatorOffset": [0, 0.5, 0], "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Read" } ] }
            """).Build();
        _builder.SpawnHero();
        Entity sign = _builder.Spawn(PlayedInteraction.Box("Sign", "Sign.fvdata", z: 2))[0];
        _builder.Run(0.05f);

        Vector3 point = _builder.Interaction.GetFocusPoint(sign);

        point.X.Should().BeApproximately(0, 0.01f);
        point.Y.Should().BeApproximately(1.85f + 0.5f, 0.05f);
        point.Z.Should().BeApproximately(2, 0.01f);
    }
}
