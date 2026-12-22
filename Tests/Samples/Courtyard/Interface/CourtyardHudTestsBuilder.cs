using System;
using System.Numerics;
using System.Text;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Kits.Dialogue;
using Straylight.Kits.Interaction;
using Straylight.Kits.Interface;
using Straylight.Kits.Inventory;
using Straylight.Kits.Map;
using Straylight.Kits.Story;
using Straylight.Samples.Courtyard.Interface;

namespace Straylight.Samples.Courtyard.Tests.Interface;

/// <summary>
/// A playing game with an interface and no window, its screen 1280 by 720, the Interaction, Inventory, Map, Dialogue, Story and Interface
/// kits, and the courtyard's pages and HUD parts (<see cref="CourtyardHud"/>) pushed into the kit's shell:
/// Ada, the player and the navigator, at the middle facing +Z (south), carrying three ales, a coat and twelve coins; a bell a metre
/// in front whose offer rings it and which talks (a line, then a choice whose first option starts the quest Ring out, done as
/// <c>Bell.Rung</c> becomes true); a well ten metres south and an inn twenty metres north on a town map of a hundred metres. Its
/// map binds Use to E, the hub to Tab, Back to Escape, Accept to Enter, the pages to R and F. Disposing it fails the test on any
/// warning or error logged (NoesisGUI logs a binding to a missing property and a missing resource).
/// </summary>
public sealed class CourtyardHudTestsBuilder : IDisposable
{
    public const float FrameSeconds = 0.02f;
    public const string Ada = "00000000000000a1";
    public const string Bell = "00000000000000b1";
    public const string Inn = "00000000000000c1";
    public const string Well = "00000000000000c2";

    public const string Tags = """
        { "tags": [ "Item.Ale", "Item.Coat", "Item.Drink", "Slot.Coat", "Interactable.Bell", "Interactor.Person", "Interaction.Action.Ring",
          "Bell.Rung", "Map.Town", "Marker.Inn", "Marker.Well", "Thing.Bell", "Speaker.Bell", "Quest.Ring", "Quest.Ring.Do", "Bell.Asked" ] }
        """;

    public const string Map = """
        {
          "actions": [
            { "id": "Input.Use", "bindings": [ { "key": "E" } ] },
            { "id": "Input.Hub", "bindings": [ { "key": "Tab" } ] },
            { "id": "Input.Back", "bindings": [ { "key": "Escape" } ] },
            { "id": "Input.Accept", "bindings": [ { "key": "Enter" } ] },
            { "id": "Input.Navigate", "bindings": [
              { "key": "Up", "value": [0, 1] }, { "key": "Left", "value": [-1, 0] }, { "key": "Down", "value": [0, -1] }, { "key": "Right", "value": [1, 0] } ] },
            { "id": "Input.NextPage", "bindings": [ { "key": "R" } ] },
            { "id": "Input.PreviousPage", "bindings": [ { "key": "F" } ] }
          ],
          "contexts": [
            { "id": "Input.Context.World", "actions": [ "Input.Use", "Input.Hub", "Input.Back" ] },
            { "id": "Input.Context.Menu", "actions": [ "Input.Back", "Input.Accept", "Input.Navigate", "Input.NextPage", "Input.PreviousPage" ] },
            { "id": "Input.Context.Dialogue", "actions": [ "Input.Accept", "Input.Back" ] }
          ],
          "world": "Input.Context.World"
        }
        """;

    private bool _showTitle;
    private Game? _game;
    private InterfaceKit? _kit;
    private HudModule? _hud;

    public CourtyardHudTestsBuilder()
    {
        Files.Add("Data/Ale.sldata", "{ \"type\": \"item\", \"id\": \"Item.Ale\", \"name\": { \"key\": \"Item.Ale.Name\", \"text\": \"Ale\" }, \"category\": \"Item.Drink\", \"weight\": 0.5, \"maxStack\": 5, \"value\": 2 }");
        Files.Add("Data/Coat.sldata", "{ \"type\": \"item\", \"id\": \"Item.Coat\", \"name\": { \"key\": \"Item.Coat.Name\", \"text\": \"Coat\" }, \"weight\": 2, \"slot\": \"Slot.Coat\" }");
        Files.Add("Data/Person.sldata", "{ \"type\": \"interactor\", \"id\": \"Interactor.Person\", \"reach\": 1.5, \"range\": 4, \"angle\": 60 }");
        Files.Add("Data/Bell.sldata", "{ \"type\": \"interactable\", \"id\": \"Interactable.Bell\", \"name\": { \"key\": \"Bell.Name\", \"text\": \"Bell\" }, \"kind\": \"Thing.Bell\", \"offers\": [ "
            + "{ \"action\": \"Interaction.Action.Ring\", \"display\": { \"key\": \"Bell.Ring\", \"text\": \"Ring\" }, \"effects\": [ { \"type\": \"addFact\", \"fact\": \"Bell.Rung\" } ] } ] }");
        Files.Add("Data/Town.sldata", "{ \"type\": \"map\", \"id\": \"Map.Town\", \"name\": { \"key\": \"Map.Town.Name\", \"text\": \"Town\" }, \"layers\": [ { \"name\": \"Streets\", \"displayName\": { \"key\": \"Map.Town.Streets\", \"text\": \"Streets\" }, \"bounds\": [-50, -50, 50, 50] } ] }");
        Files.Add("Data/Inn.sldata", "{ \"type\": \"marker\", \"id\": \"Marker.Inn\", \"name\": { \"key\": \"Marker.Inn.Name\", \"text\": \"Inn\" } }");
        Files.Add("Data/Bell.slspeaker", "{ \"id\": \"Speaker.Bell\", \"name\": { \"key\": \"Speaker.Bell.Name\", \"text\": \"The bell\" } }");
        Files.Add("Data/Ring.slquest", "{ \"id\": \"Quest.Ring\", \"name\": { \"key\": \"Quest.Ring.Name\", \"text\": \"Ring out\" }, \"objectives\": [ "
            + "{ \"id\": \"Quest.Ring.Do\", \"text\": { \"key\": \"Quest.Ring.Do\", \"text\": \"Ring the bell\" }, \"doneWhen\": [ { \"type\": \"fact\", \"fact\": \"Bell.Rung\" } ] } ] }");
        Files.Add("Flows/Bell.slflow", "{ \"nodes\": [ { \"id\": \"start\", \"type\": \"start\" }, "
            + "{ \"id\": \"hello\", \"type\": \"line\", \"text\": { \"key\": \"Bell.Hello\", \"text\": \"Dong.\" } }, "
            + "{ \"id\": \"ask\", \"type\": \"choice\", \"options\": [ { \"text\": { \"key\": \"Bell.Ask\", \"text\": \"Ring?\" }, "
            + "\"effects\": [ { \"type\": \"startQuest\", \"quest\": \"Quest.Ring\" } ] }, { \"text\": { \"key\": \"Bell.Bye\", \"text\": \"Bye.\" } } ] }, "
            + "{ \"id\": \"end\", \"type\": \"end\" } ], "
            + "\"links\": [ { \"from\": \"start\", \"to\": \"hello\" }, { \"from\": \"hello\", \"to\": \"ask\" }, { \"from\": \"ask\", \"output\": \"first\", \"to\": \"end\" }, "
            + "{ \"from\": \"ask\", \"output\": \"second\", \"to\": \"end\" } ] }");
        Files.Add("Data/Well.sldata", "{ \"type\": \"marker\", \"id\": \"Marker.Well\", \"name\": { \"key\": \"Marker.Well.Name\", \"text\": \"Well\" } }");
    }

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public InteractionKit Interaction { get; } = new InteractionKit();

    public InventoryKit Inventory { get; } = new InventoryKit();

    public MapKit MapKit { get; } = new MapKit();

    public DialogueKit Dialogue { get; } = new DialogueKit();

    public StoryKit Story { get; } = new StoryKit();

    public InterfaceKit Kit
    {
        get
        {
            return _kit!;
        }
    }

    /// <summary>The courtyard's pages and HUD parts.</summary>
    public CourtyardHud Hud
    {
        get
        {
            return _hud!.Hud!;
        }
    }

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    /// <summary>The title's menu shows as the game starts.</summary>
    public CourtyardHudTestsBuilder WithTitle()
    {
        _showTitle = true;
        return this;
    }

    public Game Build()
    {
        string scene = "{ \"entities\": [ "
            + "{ \"id\": \"" + Ada + "\", \"name\": \"Ada\", \"transform\": { \"position\": [0, 0, 0] }, "
            + "\"interactor\": { \"definition\": \"Interactor.Person\", \"player\": true }, \"mapNavigator\": { }, "
            + "\"inventory\": { \"money\": 12, \"items\": [ { \"item\": \"Item.Ale\", \"count\": 3 }, { \"item\": \"Item.Coat\" } ] } }, "
            + "{ \"id\": \"" + Bell + "\", \"name\": \"Bell\", \"transform\": { \"position\": [0, 0, 1] }, \"interactable\": { \"definition\": \"Interactable.Bell\" }, "
            + "\"dialogue\": { \"speaker\": \"Speaker.Bell\", \"conversation\": \"Flows/Bell.slflow\" } }, "
            + "{ \"id\": \"" + Inn + "\", \"name\": \"Inn\", \"transform\": { \"position\": [0, 0, -20] }, \"mapMarker\": { \"definition\": \"Marker.Inn\" } }, "
            + "{ \"id\": \"" + Well + "\", \"name\": \"Well\", \"transform\": { \"position\": [0, 0, 10] }, \"mapMarker\": { \"definition\": \"Marker.Well\" } } ] }";
        Files.Add("Start.slscene", scene);
        Files.Add("Tags.sltags", Tags);
        Files.Add("Input/Controls.slinput", Map);
        _kit = new InterfaceKit(_showTitle, "0.1");
        _hud = new HudModule(this);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.Interface = true;
        options.InputMap = "Input/Controls.slinput";
        options.TagsFile = "Tags.sltags";
        options.DataFolder = "Data";
        options.Seed = 5;
        options.Modules = new GameModule[] { Interaction, Inventory, MapKit, Dialogue, Story, _kit, _hud };
        options.StartScene = "Start.slscene";
        _game = Game.Create(options);
        _game.UI!.LayoutSize = new Vector2(1280, 720);
        return _game;
    }

    public Entity Find(string id)
    {
        Entity found = _game!.Names.Find(EntityId.Parse(id));
        found.IsNone.Should().BeFalse("the entity " + id + " is loaded");
        return found;
    }

    /// <summary>The content of the page the hub shows.</summary>
    public T Shown<T>()
        where T : MenuContent
    {
        MenuContent? content = Kit.HubMenu!.Menu.Current.Content;
        T? shown = content as T;
        shown.Should().NotBeNull("the hub shows a " + typeof(T).Name);
        return shown!;
    }

    /// <summary>Ada talks to the bell, as a Talk offer would, and a frame goes by.</summary>
    public void Talk()
    {
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse("{ \"type\": \"talk\" }");
        Framework.Rules.Effect talk = _game!.Rules.ReadEffect(document.RootElement);
        Framework.Rules.RuleContext context = _game.Flow.CreateContext(Find(Ada), Find(Bell));
        talk.Apply(in context);
        Frame();
    }

    public void Frame()
    {
        _game!.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
        _game.RunFrame();
    }

    public void Run(float seconds)
    {
        int frames = (int)MathF.Ceiling((seconds / FrameSeconds) - 0.001f);
        for (int i = 0; i < frames; i++)
        {
            Frame();
        }
    }

    /// <summary>Presses the key for a frame and lets it go the next.</summary>
    public void Tap(Key key)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.KeyDown(key));
        Frame();
        _game.Engine.Input!.Events.Add(InputEvent.KeyUp(key));
        Frame();
    }

    public string Warnings()
    {
        _game!.Engine.Log.Flush();
        StringBuilder text = new StringBuilder();
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Warning)
            {
                text.Append(Output.GetText(i));
                text.Append('\n');
            }
        }

        return text.ToString();
    }

    public void Dispose()
    {
        string warnings = string.Empty;
        if (_game is not null)
        {
            warnings = Warnings();
            _game.Dispose();
        }

        if (warnings.Length > 0)
        {
            Assert.Fail("Something was logged: " + warnings);
        }
    }

    /// <summary>Adds the courtyard's pages and HUD parts as the courtyard's kit does, without the rest of the courtyard.</summary>
    private sealed class HudModule : GameModule
    {
        private readonly CourtyardHudTestsBuilder _builder;

        public HudModule(CourtyardHudTestsBuilder builder)
        {
            _builder = builder;
        }

        public CourtyardHud? Hud { get; private set; }

        public override string Name
        {
            get
            {
                return "Courtyard HUD";
            }
        }

        public override void Load(Game game)
        {
        }

        public override void Start(Game game)
        {
            Hud = new CourtyardHud(game, _builder.Kit, _builder.Interaction.Interactions, _builder.Inventory.Inventories, _builder.MapKit.Maps,
                _builder.Dialogue.Conversations, _builder.Story.Quests);
            game.Frame.Add(FramePhaseType.Interface, Hud);
        }
    }
}
