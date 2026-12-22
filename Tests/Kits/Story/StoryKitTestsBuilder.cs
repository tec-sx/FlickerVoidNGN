using System;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Story.Tests;

/// <summary>
/// A playing game with no presentation and the Story kit, its quests <c>.slquest</c> files in memory: the dry well (starts as
/// <c>Heard.Well</c> becomes true; ask about it, done by <c>Asked.Well</c>; look down it, done by an effect; an optional rope; sets
/// <c>Well.Done</c> as it is completed) and the inn (started by an effect, failed as <c>Inn.Closed</c> becomes true, its one
/// objective done by <c>Inn.Paid</c>) and the oath (its one objective done by a tag the player carries). Disposing it fails the test on any warning or error logged.
/// </summary>
public sealed class StoryKitTestsBuilder : IDisposable
{
    public const float FrameSeconds = 0.02f;

    public const string Tags = """
        { "tags": [ "Quest.Well", "Quest.Well.Ask", "Quest.Well.Look", "Quest.Well.Rope", "Quest.Inn", "Quest.Inn.Pay", "Heard.Well",
          "Asked.Well", "Well.Done", "Inn.Closed", "Inn.Paid", "Quest.Oath", "Quest.Oath.Swear", "Status.Sworn", "Pause.Page" ] }
        """;

    public const string Well = """
        {
          "id": "Quest.Well", "name": { "key": "Quest.Well.Name", "text": "The dry well" },
          "startWhen": [ { "type": "fact", "fact": "Heard.Well" } ],
          "objectives": [
            { "id": "Quest.Well.Ask", "text": { "key": "Quest.Well.Ask", "text": "Ask about the well" }, "doneWhen": [ { "type": "fact", "fact": "Asked.Well" } ] },
            { "id": "Quest.Well.Look", "text": { "key": "Quest.Well.Look", "text": "Look down the well" } },
            { "id": "Quest.Well.Rope", "text": { "key": "Quest.Well.Rope", "text": "Find a rope" }, "optional": true }
          ],
          "onCompleted": [ { "type": "setFact", "fact": "Well.Done", "value": true } ]
        }
        """;

    public const string Inn = """
        {
          "id": "Quest.Inn", "name": { "key": "Quest.Inn.Name", "text": "A bed for the night" },
          "objectives": [ { "id": "Quest.Inn.Pay", "text": { "key": "Quest.Inn.Pay", "text": "Pay for a room" }, "doneWhen": [ { "type": "fact", "fact": "Inn.Paid" } ] } ],
          "failWhen": [ { "type": "fact", "fact": "Inn.Closed" } ]
        }
        """;

    public const string Oath = """
        {
          "id": "Quest.Oath", "name": { "key": "Quest.Oath.Name", "text": "An oath" },
          "objectives": [ { "id": "Quest.Oath.Swear", "text": { "key": "Quest.Oath.Swear", "text": "Swear it" }, "doneWhen": [ { "type": "hasTag", "tag": "Status.Sworn", "on": "instigator" } ] } ]
        }
        """;

    private Game? _game;

    public StoryKitTestsBuilder()
    {
        Files.Add("Data/Well.slquest", Well);
        Files.Add("Data/Inn.slquest", Inn);
        Files.Add("Data/Oath.slquest", Oath);
    }

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public StoryKit Kit { get; } = new StoryKit();

    public Quests Quests
    {
        get
        {
            return Kit.Quests;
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
        Files.Add("Start.slscene", "{ \"entities\": [ ] }");
        Files.Add("Tags.sltags", Tags);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.TagsFile = "Tags.sltags";
        options.DataFolder = "Data";
        options.Seed = 5;
        options.Modules = new GameModule[] { Kit };
        options.StartScene = "Start.slscene";
        _game = Game.Create(options);
        return _game;
    }

    public QuestDefinition Quest(string id)
    {
        return _game!.Definitions.Get<QuestDefinition>(_game.Tags.Get(id));
    }

    public void SetFact(string name)
    {
        _game!.Facts.Set(_game.Tags.Get(name), FactValue.From(true));
    }

    public bool Fact(string name)
    {
        return _game!.Facts.GetBool(_game.Tags.Get(name));
    }

    public void Apply(string effect)
    {
        using JsonDocument document = JsonDocument.Parse(effect);
        Effect read = _game!.Rules.ReadEffect(document.RootElement);
        RuleContext context = _game.Flow.CreateContext(Framework.Entities.Entity.None, Framework.Entities.Entity.None);
        read.Apply(in context);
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

    /// <summary>A few frames, for a fact set now to be seen by the quests.</summary>
    public void Settle()
    {
        Frame();
        Frame();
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
        if (_game is null)
        {
            return;
        }

        string warnings = Warnings();
        _game.Dispose();
        if (warnings.Length > 0)
        {
            Assert.Fail("Something was logged: " + warnings);
        }
    }
}
