using System;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Dialogue.Tests;

/// <summary>
/// A playing game with no presentation and the Dialogue kit: Ada, the player, and Mara, whose conversation (<c>Flows/Mara.slflow</c>)
/// greets, then offers to ask about the well, to pay (locked without <c>Ada.Rich</c>) or to leave; asking sets <c>Asked.Well</c> and
/// Mara answers. Mara speaks as <c>Speaker.Mara</c> (a <c>.slspeaker</c> file). The map binds Accept to Enter, Back to Escape and the
/// choices to 1, 2 and 3. Disposing it fails the test on any warning or error logged.
/// </summary>
public sealed class DialogueKitTestsBuilder : IDisposable
{
    public const float FrameSeconds = 0.02f;
    public const string Ada = "00000000000000a1";
    public const string Mara = "00000000000000b1";

    public const string Tags = """
        { "tags": [ "Speaker.Mara", "Speaker.Ada", "Asked.Well", "Ada.Rich" ] }
        """;

    public const string Map = """
        {
          "actions": [
            { "id": "Input.Accept", "bindings": [ { "key": "Enter" } ] },
            { "id": "Input.Back", "bindings": [ { "key": "Escape" } ] },
            { "id": "Input.Choice.1", "bindings": [ { "key": "Number1" } ] },
            { "id": "Input.Choice.2", "bindings": [ { "key": "Number2" } ] },
            { "id": "Input.Choice.3", "bindings": [ { "key": "Number3" } ] }
          ],
          "contexts": [
            { "id": "Input.Context.World", "actions": [ "Input.Back" ] },
            { "id": "Input.Context.Dialogue", "actions": [ "Input.Accept", "Input.Back", "Input.Choice.1", "Input.Choice.2", "Input.Choice.3" ] }
          ],
          "world": "Input.Context.World"
        }
        """;

    public const string Conversation = """
        {
          "nodes": [
            { "id": "start", "type": "start" },
            { "id": "hello", "type": "line", "text": { "key": "Mara.Hello", "text": "Evening." } },
            { "id": "ask", "type": "choice", "options": [
              { "text": { "key": "Mara.AskWell", "text": "The well?" }, "effects": [ { "type": "setFact", "fact": "Asked.Well", "value": true } ] },
              { "text": { "key": "Mara.Pay", "text": "Here, for you." },
                "conditions": [ { "type": "fact", "fact": "Ada.Rich", "failureText": { "key": "Mara.NoMoney", "text": "Not enough money" } } ] },
              { "text": { "key": "Mara.Leave", "text": "Goodbye." } } ] },
            { "id": "well", "type": "line", "speaker": "Speaker.Mara", "text": { "key": "Mara.Well", "text": "Dry since spring." } },
            { "id": "bye", "type": "line", "speaker": "Speaker.Ada", "seconds": 1, "text": { "key": "Ada.Bye", "text": "Goodbye." } },
            { "id": "end", "type": "end" }
          ],
          "links": [
            { "from": "start", "to": "hello" },
            { "from": "hello", "to": "ask" },
            { "from": "ask", "output": "first", "to": "well" },
            { "from": "ask", "output": "second", "to": "end" },
            { "from": "ask", "output": "third", "to": "bye" },
            { "from": "well", "to": "end" },
            { "from": "bye", "to": "end" }
          ]
        }
        """;

    private Game? _game;

    public DialogueKitTestsBuilder()
    {
        Files.Add("Data/Mara.slspeaker", "{ \"id\": \"Speaker.Mara\", \"name\": { \"key\": \"Speaker.Mara.Name\", \"text\": \"Mara\" }, \"portrait\": \"Portraits/Mara.png\" }");
        Files.Add("Data/Ada.slspeaker", "{ \"id\": \"Speaker.Ada\", \"name\": { \"key\": \"Speaker.Ada.Name\", \"text\": \"Ada\" } }");
        Files.Add("Flows/Mara.slflow", Conversation);
    }

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public DialogueKit Kit { get; } = new DialogueKit();

    public Conversations Conversations
    {
        get
        {
            return Kit.Conversations;
        }
    }

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public Game Build()
    {
        string scene = "{ \"entities\": [ "
            + "{ \"id\": \"" + Ada + "\", \"name\": \"Ada\", \"transform\": { \"position\": [0, 0, 0] }, \"dialogue\": { \"speaker\": \"Speaker.Ada\" } }, "
            + "{ \"id\": \"" + Mara + "\", \"name\": \"Mara\", \"transform\": { \"position\": [0, 0, 1] }, "
            + "\"dialogue\": { \"speaker\": \"Speaker.Mara\", \"conversation\": \"Flows/Mara.slflow\" } } ] }";
        Files.Add("Start.slscene", scene);
        Files.Add("Tags.sltags", Tags);
        Files.Add("Input/Controls.slinput", Map);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.InputMap = "Input/Controls.slinput";
        options.TagsFile = "Tags.sltags";
        options.DataFolder = "Data";
        options.Seed = 5;
        options.Modules = new GameModule[] { Kit };
        options.StartScene = "Start.slscene";
        _game = Game.Create(options);
        return _game;
    }

    public Entity Find(string id)
    {
        Entity found = _game!.Names.Find(EntityId.Parse(id));
        found.IsNone.Should().BeFalse("the entity " + id + " is loaded");
        return found;
    }

    /// <summary>Ada talks to Mara, as a Talk offer would, and a frame goes by.</summary>
    public void Talk()
    {
        using JsonDocument document = JsonDocument.Parse("{ \"type\": \"talk\" }");
        Effect talk = _game!.Rules.ReadEffect(document.RootElement);
        Entity ada = Find(Ada);
        Entity mara = Find(Mara);
        RuleContext context = _game.Flow.CreateContext(ada, mara);
        talk.Apply(in context);
        Frame();
    }

    public string Said()
    {
        Framework.Texts.LocalizedText text = Conversations.Text;
        return _game!.Texts.Get(in text);
    }

    public bool Fact(string name)
    {
        return _game!.Facts.GetBool(_game.Tags.Get(name));
    }

    public bool Check(string condition)
    {
        using JsonDocument document = JsonDocument.Parse(condition);
        Condition read = _game!.Rules.ReadCondition(document.RootElement);
        RuleContext context = _game.Flow.CreateContext(Framework.Entities.Entity.None, Framework.Entities.Entity.None);
        return read.Evaluate(in context);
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
}
