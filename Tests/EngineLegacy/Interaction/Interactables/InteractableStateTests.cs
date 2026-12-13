using System.Numerics;
using System.Text.Json.Nodes;

using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Interaction.Interactors;
using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Outlines;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Saves;

namespace FlickerVoid.EngineLegacy.Interaction.Tests.Interactables;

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
    public void AHighlightSetupKeepsTheDefaultsItsFileLeavesOut()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        _builder.SpawnHero();
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2, extra: """, "focusHighlight": { "setup": { "priority": 4 } } """))[0];

        _builder.Run(0.2f);

        _builder.World.Get<Outline>(lever).Color.Should().Be(Vector3.One);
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

    [Fact]
    public void ADependencyListedByTwoStaysSuppressedUntilBothAreCompleted()
    {
        _builder.WithFile("Once.fvdata", """{ "type": "interactable", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use", "uses": 1 } ] }""")
            .WithFile("Lever.fvdata", PlayedInteraction.Lever)
            .Build();
        Entity clicker = _builder.Spawn(Clicker("Clicker"))[0];
        Entity door = _builder.Spawn(PlayedInteraction.Box("Door", "Lever.fvdata", z: 2, x: 3))[0];
        string dependsOnDoor = """, "interactable": { "definition": "Once.fvdata", "dependencies": ["Door"] } """;
        Entity first = _builder.Spawn(PlayedInteraction.Box("First", "Once.fvdata", z: 2, extra: dependsOnDoor))[0];
        Entity second = _builder.Spawn(PlayedInteraction.Box("Second", "Once.fvdata", z: 2, x: -1, extra: dependsOnDoor))[0];

        Press(clicker, first);
        InteractableState oneLeft = _builder.Interaction.GetInteractableState(door);
        Press(clicker, second);

        _builder.Interaction.GetInteractableState(first).Should().Be(InteractableState.Completed);
        oneLeft.Should().Be(InteractableState.Suppressed, "the second lever is not completed yet");
        _builder.Interaction.GetInteractableState(door).Should().Be(InteractableState.Awake);
    }

    [Fact]
    public void TheOutlineStaysWhileAnyInteractorFocusesIt()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        IReadOnlyList<Entity> clickers = _builder.Spawn(Clicker("Left") + ", " + Clicker("Right"));
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2, extra: """, "focusHighlight": {} """))[0];
        _builder.Send(new FocusCommand(clickers[0], lever));
        _builder.Send(new FocusCommand(clickers[1], lever));

        _builder.Send(new FocusCommand(clickers[0], Entity.Null));
        bool kept = _builder.World.Has<Outline>(lever);
        _builder.Send(new FocusCommand(clickers[1], Entity.Null));

        kept.Should().BeTrue();
        _builder.World.Has<Outline>(lever).Should().BeFalse();
    }

    [Fact]
    public void AMaterialHighlightPutsTheMaterialsBackOnceTheLastInteractorLooksAway()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        IReadOnlyList<Entity> clickers = _builder.Spawn(Clicker("Left") + ", " + Clicker("Right"));
        string looks = """, "meshRenderer": { "mesh": "Lever.glb", "materials": ["Iron.fvmat"] }, "focusHighlight": { "setup": { "type": "Material", "material": "Glow.fvmat" } } """;
        Entity lever = _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2, extra: looks))[0];
        _builder.Send(new FocusCommand(clickers[0], lever));
        _builder.Send(new FocusCommand(clickers[1], lever));

        _builder.Send(new FocusCommand(clickers[0], Entity.Null));
        string[]? kept = _builder.World.Get<MeshRenderer>(lever).Materials;
        _builder.Send(new FocusCommand(clickers[1], Entity.Null));

        kept.Should().NotBeNull().And.OnlyContain(material => material == "Glow.fvmat");
        _builder.World.Get<MeshRenderer>(lever).Materials.Should().Equal("Iron.fvmat");
    }

    [Fact]
    public void ASaveKeepsTheCooldownLeftAndACompletion()
    {
        _builder.WithFile("Rest.fvdata", """{ "type": "interactable", "cooldown": 2, "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use" } ] }""")
            .WithFile("Once.fvdata", """{ "type": "interactable", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use", "uses": 1 } ] }""")
            .Build();
        Entity clicker = _builder.Spawn(Clicker("Clicker"))[0];
        Entity resting = _builder.Spawn(PlayedInteraction.Box("Resting", "Rest.fvdata", z: 2))[0];
        Entity once = _builder.Spawn(PlayedInteraction.Box("Once", "Once.fvdata", z: 2, x: -1))[0];
        Entity fresh = _builder.Spawn(PlayedInteraction.Box("Fresh", "Once.fvdata", z: 2, x: 1))[0];
        Press(clicker, resting);
        Press(clicker, once);
        SaveState state = _builder.Game.SaveStates.States.Single(saved => saved.Key == "interactable");
        JsonNode? restingSaved = state.Write(resting);
        JsonNode? onceSaved = state.Write(once);
        _builder.Run(1);

        state.Read(resting, restingSaved);
        state.Read(fresh, onceSaved);

        _builder.Interaction.GetInteractableState(resting).Should().Be(InteractableState.Cooldown);
        _builder.World.Get<ActiveInteractable>(resting).Cooldown.Should().BeApproximately(2, 0.01f);
        _builder.Interaction.GetInteractableState(fresh).Should().Be(InteractableState.Completed);
        _builder.World.Get<OwnedTags>(fresh).Tags.Should().Equal(new Tag("Interaction.State.Completed"));
    }

    /// <summary>An interactor without a definition, focused by commands and reaching 5 m, at the origin.</summary>
    private static string Clicker(string name)
    {
        return $$"""{ "name": "{{name}}", "components": { "transform": {}, "interactor": { "reach": 5 } } }""";
    }

    private void Press(Entity interactor, Entity target)
    {
        _builder.Send(new FocusCommand(interactor, target));
        _builder.Send(new InteractionInput(interactor, Use, InputPhase.Pressed));
    }
}
