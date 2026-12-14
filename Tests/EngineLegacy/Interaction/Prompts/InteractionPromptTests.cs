using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Interactors;
using FlickerVoid.EngineLegacy.Interaction.Prompts;
using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EngineLegacy.Interaction.Tests.Prompts;

public sealed class InteractionPromptTests : IDisposable
{
    private const string Ui = """
        {
          "type": "interactionUi",
          "defaultIndicator": "Images/Dot.png",
          "indicators": [ { "type": "Interactable.Door", "image": "Images/Door.png" } ]
        }
        """;

    private readonly InteractionPromptTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Theory]
    [InlineData("Interactable.Door.Cellar", "Images/Door.png")]
    [InlineData("Interactable.Door", "Images/Door.png")]
    [InlineData("Interactable.Item", "Images/Dot.png")]
    public void TheIndicatorIsTheTypesOwnElseItsNearestParentsElseTheDefault(string type, string image)
    {
        InteractionUiSettings settings = new()
        {
            DefaultIndicator = "Images/Dot.png",
            Indicators = [new FocusIndicator { Type = new Tag("Interactable.Door"), Image = "Images/Door.png" }],
        };

        settings.ResolveIndicator(new Tag(type)).Should().Be(image);
    }

    [Fact]
    public void ThePromptFollowsTheFocusItsIndicatorAndItsOffers()
    {
        _builder.WithFile("Ui.fvdata", Ui)
            .WithFile("Door.fvdata", """{ "type": "interactable", "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Open" } ] }""")
            .Build();
        Entity hero = _builder.SpawnHero(""", "interactionPrompt": { "settings": "Ui.fvdata" } """);
        _builder.Spawn(PlayedInteraction.Box("Door", "Door.fvdata", z: 2));

        _builder.Run(0.2f);
        ActivePrompt prompt = _builder.Game.Services.GetService<InteractionPromptSystem>()!.GetPrompt(hero)!;

        prompt.Focus.Should().NotBe(Entity.Null);
        prompt.Indicator.Should().Be("Images/Dot.png");
        prompt.Offers.Should().ContainSingle().Which.Action.Should().Be(new Tag("Interaction.Action.Open"));
    }

    [Fact]
    public void AnInteractableThatHidesItsOffersShowsOnlyTheIndicatorAndAHoldShowsItsProgress()
    {
        _builder.WithFile("Ui.fvdata", Ui)
            .WithFile("Valve.fvdata", """
                { "type": "interactable", "showOffers": false, "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use", "gesture": { "mode": "Hold", "duration": 1 } } ] }
                """)
            .Build();
        Entity hero = _builder.SpawnHero(""", "interactionPrompt": { "settings": "Ui.fvdata" } """);
        _builder.Spawn(PlayedInteraction.Box("Valve", "Valve.fvdata", z: 2));
        _builder.Run(0.2f);
        ActivePrompt prompt = _builder.Game.Services.GetService<InteractionPromptSystem>()!.GetPrompt(hero)!;
        int listed = prompt.Offers.Count;

        _builder.Send(new InteractionInput(hero, new Tag("Input.Use"), InputPhase.Pressed));
        _builder.Run(0.5f);
        float halfway = prompt.Progress;
        _builder.Run(0.6f);

        listed.Should().Be(0);
        halfway.Should().BeApproximately(0.5f, 0.05f);
        prompt.EndedAction.Should().Be(new Tag("Interaction.Action.Use"));
        prompt.EndedWell.Should().BeTrue();
    }

    [Fact]
    public void AModesOverlayShowsWhileItIsOn()
    {
        _builder.WithFile("Hero.fvdata", """
            {
              "type": "interactor",
              "defaultMode": { "tag": "Interactor.Mode.Default" },
              "modes": [ { "tag": "Interactor.Mode.Aim", "detection": { "overlay": "Overlays/Magnifier.xaml" } } ]
            }
            """).Build();
        Entity hero = _builder.SpawnHero(""", "interactionPrompt": {} """);

        _builder.Interaction.PushMode(hero, new Tag("Interactor.Mode.Aim"));
        _builder.Game.Events.Dispatch();
        ActivePrompt prompt = _builder.Game.Services.GetService<InteractionPromptSystem>()!.GetPrompt(hero)!;

        prompt.Overlay.Should().Be("Overlays/Magnifier.xaml");
    }

    [Fact]
    public void TheContentCheckFindsDefinitionsAndEntitiesWrittenWrong()
    {
        _builder.WithFile("Broken.fvdata", """
            {
              "type": "interactable",
              "offers": [
                { "input": "Input.Use", "action": "Open" },
                { "action": "Interaction.Action.Use" },
                { "input": "Input.Look", "action": "Interaction.Action.Look", "uses": 0 }
              ]
            }
            """)
            .WithFile("Modeless.fvdata", """{ "type": "interactor", "kind": "Interactor.Tag.Player", "modes": [] }""")
            .WithFile("Twice.fvdata", """
                { "type": "interactor", "defaultMode": { "tag": "Interactor.Mode.Default" }, "modes": [ { "tag": "Interactor.Mode.Default" }, { "tag": "Interactor.Mode.Aim", "detection": { "traceRange": 0 } }, { "tag": "Interactor.Mode.Squint", "detection": { "alignmentAngle": 0 } } ] }
                """)
            .WithFile("Level.fvscene", """
                { "entities": [
                  { "name": "Ghost", "components": { "interactionPrompt": {}, "focusHighlight": {} } },
                  { "name": "Blank", "components": { "interactable": {} } }
                ] }
                """)
            .Build();
        File.Delete(Path.Combine(_builder.Folder, "Hero.fvdata"));

        IReadOnlyList<ContentProblem> problems = _builder.Check();

        problems.Select(problem => $"{problem.Path}: {problem.Message}").Should().Contain(
        [
            "Broken.fvdata: The offer for Input.Use does Open, which is not under Interaction.Action.",
            "Broken.fvdata: An offer has no input.",
            "Broken.fvdata: The offer for Input.Look has no uses, so it can never be done.",
            "Twice.fvdata: The mode Interactor.Mode.Default is declared more than once.",
            "Twice.fvdata: The mode Interactor.Mode.Aim needs a trace radius of 0 or more, and a range and tick interval above 0.",
            "Twice.fvdata: The mode Interactor.Mode.Squint needs an alignment angle from 1 to 90 degrees.",
            "Level.fvscene: Ghost: Its interactionPrompt needs an interactor on the same entity.",
            "Level.fvscene: Ghost: Its focusHighlight needs an interactable on the same entity.",
            "Level.fvscene: Blank: Its interactable names no definition, so it can never be used.",
        ]);
        problems.Should().NotContain(problem => problem.Path == "Modeless.fvdata", "an interactor without a default mode is one clicks focus");
    }

    [Fact]
    public void TheIndicatorIsPlacedOnTheScreenThroughTheLiveCamera()
    {
        _builder.WithFile("Lever.fvdata", PlayedInteraction.Lever).Build();
        _builder.Spawn("""{ "name": "Camera", "components": { "transform": { "position": [0, 1.6, -3], "rotation": [0, 1, 0, 0] }, "camera": {} } }""");
        Entity hero = _builder.SpawnHero(""", "interactionPrompt": {} """);
        _builder.Spawn(PlayedInteraction.Box("Lever", "Lever.fvdata", z: 2));
        _builder.Run(0.2f);

        bool placed = _builder.Game.Services.GetService<InteractionPromptSystem>()!.TryGetIndicatorPosition(hero, 800, 600, out Vector2 position);

        placed.Should().BeTrue();
        position.X.Should().BeApproximately(400, 1);
        position.Y.Should().BeApproximately(300, 1);
    }
}
