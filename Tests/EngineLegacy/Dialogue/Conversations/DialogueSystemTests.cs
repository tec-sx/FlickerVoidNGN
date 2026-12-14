using Arch.Core;

using FlickerVoid.EngineLegacy.Dialogue.Barks;
using FlickerVoid.EngineLegacy.Dialogue.Conversations;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Dialogue.Tests.Conversations;

public sealed class DialogueSystemTests : IDisposable
{
    private const string Greeting = """{ "$type": "line", "id": "hello", "text": { "key": "Test.WelcomeToTheFox", "text": "Welcome to the Fox." } }""";
    private const string Reply = """{ "$type": "line", "id": "reply", "speaker": "Character.Hero", "text": { "key": "Test.Thanks", "text": "Thanks." } }""";
    private const string End = """{ "$type": "finish", "id": "end" }""";
    private const string Start = """{ "$type": "start", "id": "start" }""";

    private static readonly Tag Asked = new("Fact.Inn.Asked");
    private static readonly Tag Coins = new("Fact.Hero.Coins");

    private readonly DialogueSystemTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void AConversationPlaysItsLinesAndEndsWithItsGraph()
    {
        _builder.WithGraph($"{Start}, {Greeting}, {Reply}, {End}", """
            { "from": "start", "to": "hello" }, { "from": "hello", "to": "reply" }, { "from": "reply", "to": "end" }
            """).Build();
        (Entity hero, Entity innkeeper) = _builder.Pair();
        List<LineStartedEvent> lines = _builder.Collect<LineStartedEvent>();
        List<ConversationEndedEvent> ended = _builder.Collect<ConversationEndedEvent>();

        bool started = _builder.Dialogue.Start(hero, innkeeper);
        _builder.Wait(0.1);
        bool talking = _builder.Dialogue.IsInConversation;
        _builder.Wait(3);

        started.Should().BeTrue();
        talking.Should().BeTrue();
        lines.Select(sent => (sent.Line.Text.Text, sent.Line.SpeakerEntity)).Should().Equal(("Welcome to the Fox.", innkeeper), ("Thanks.", hero));
        lines[0].Line.Duration.Should().Be(1);
        ended.Should().ContainSingle();
        _builder.Dialogue.IsInConversation.Should().BeFalse();
    }

    [Fact]
    public void TheGameCantBeSavedDuringAConversation()
    {
        _builder.WithGraph($"{Start}, {Greeting}, {End}", """{ "from": "start", "to": "hello" }, { "from": "hello", "to": "end" }""").Build();
        (Entity hero, Entity innkeeper) = _builder.Pair();

        _builder.Dialogue.Start(hero, innkeeper);
        bool savedWhileTalking = _builder.Saves.Save("Slot1");
        _builder.Dialogue.End();
        bool savedAfter = _builder.Saves.Save("Slot1");

        savedWhileTalking.Should().BeFalse();
        savedAfter.Should().BeTrue();
    }

    [Fact]
    public void ALoadEndsTheConversation()
    {
        _builder.WithGraph($"{Start}, {Greeting}, {End}", """{ "from": "start", "to": "hello" }, { "from": "hello", "to": "end" }""").Build();
        (Entity hero, Entity innkeeper) = _builder.Pair();
        _builder.Saves.Save("Slot1");
        _builder.Dialogue.Start(hero, innkeeper);

        bool loaded = _builder.Saves.Load("Slot1");

        loaded.Should().BeTrue();
        _builder.Dialogue.IsInConversation.Should().BeFalse();
        _builder.Saves.CanSave.Should().BeTrue();
    }

    [Fact]
    public void LeavingTheSceneEndsTheConversation()
    {
        _builder.WithGraph($"{Start}, {Greeting}, {End}", """{ "from": "start", "to": "hello" }, { "from": "hello", "to": "end" }""")
            .WithFile("Street.fvscene", """{ "entities": [] }""")
            .Build();
        (Entity hero, Entity innkeeper) = _builder.Pair();
        _builder.Travel.Travel("Street.fvscene");
        _builder.Dialogue.Start(hero, innkeeper);

        _builder.Travel.Travel("Street.fvscene");

        _builder.Dialogue.IsInConversation.Should().BeFalse();
        _builder.Saves.CanSave.Should().BeTrue();
    }

    [Fact]
    public void OnlyOneConversationRunsAtATime()
    {
        _builder.WithGraph($"{Start}, {Greeting}", """{ "from": "start", "to": "hello" }""").Build();
        (Entity hero, Entity innkeeper) = _builder.Pair();
        _builder.Dialogue.Start(hero, innkeeper);

        bool second = _builder.Dialogue.Start(hero, innkeeper);

        second.Should().BeFalse();
    }

    [Fact]
    public void AdvanceSkipsALineAndALineWaitingForInputWaitsForIt()
    {
        string waiting = """{ "$type": "line", "id": "reply", "text": { "key": "Test.TakeYourTime", "text": "Take your time." }, "waitForInput": true }""";
        _builder.WithGraph($"{Start}, {Greeting}, {waiting}", """
            { "from": "start", "to": "hello" }, { "from": "hello", "to": "reply" }
            """).Build();
        (Entity hero, Entity innkeeper) = _builder.Pair();
        _builder.Dialogue.Start(hero, innkeeper);

        _builder.Dialogue.Advance();
        string second = _builder.Dialogue.CurrentLine.Text.Text;
        _builder.Wait(5);
        string stillSecond = _builder.Dialogue.CurrentLine.Text.Text;
        _builder.Dialogue.Advance();

        second.Should().Be("Take your time.");
        stillSecond.Should().Be("Take your time.");
        _builder.Dialogue.IsInConversation.Should().BeFalse();
    }

    [Fact]
    public void ChoicesHideOrLockTheOptionsWhoseConditionsFailAndFollowThePickedOne()
    {
        string choice = """
            { "$type": "choice", "id": "ask", "options": [
              { "text": { "key": "Test.AnyRumours", "text": "Any rumours?" }, "onChosen": { "effects": [ { "$type": "fact", "fact": "Fact.Inn.Asked" } ] } },
              { "text": { "key": "Test.ARoomPlease", "text": "A room, please." }, "conditions": { "conditions": [ { "$type": "fact", "fact": "Fact.Hero.Coins", "value": 5 } ], "failurePresentation": "ShowLockedWithReason", "failureReason": { "key": "Test.FiveCoins", "text": "Five coins." } } },
              { "text": { "key": "Test.SecretPassword", "text": "Secret password." }, "conditions": { "conditions": [ { "$type": "fact", "fact": "Fact.Inn.Password" } ] } }
            ] }
            """;
        _builder.WithGraph($"{Start}, {choice}, {Reply}", """
            { "from": "start", "to": "ask" }, { "from": "ask", "output": "First", "to": "reply" }
            """).Build();
        (Entity hero, Entity innkeeper) = _builder.Pair();
        _builder.Game.Facts.SetFact(Coins, 2);
        List<ChoicesPresentedEvent> presented = _builder.Collect<ChoicesPresentedEvent>();
        _builder.Dialogue.Start(hero, innkeeper);
        _builder.Game.Events.Dispatch();

        bool locked = _builder.Dialogue.Choose(1);
        bool picked = _builder.Dialogue.Choose(0);

        presented.Should().ContainSingle();
        presented[0].Choices.Should().Equal(
            new DialogueChoice(0, new LocalizedText("Test.AnyRumours", "Any rumours?"), true, new LocalizedText()),
            new DialogueChoice(1, new LocalizedText("Test.ARoomPlease", "A room, please."), false, new LocalizedText("Test.FiveCoins", "Five coins.")));
        locked.Should().BeFalse();
        picked.Should().BeTrue();
        _builder.Game.Facts.GetFact(Asked).Should().Be(1);
        _builder.Dialogue.CurrentLine.Text.Text.Should().Be("Thanks.");
    }

    [Fact]
    public void AChoiceWithNothingAvailableEndsTheConversation()
    {
        string choice = """
            { "$type": "choice", "id": "ask", "options": [
              { "text": { "key": "Test.SecretPassword", "text": "Secret password." }, "conditions": { "conditions": [ { "$type": "fact", "fact": "Fact.Inn.Password" } ] } }
            ] }
            """;
        _builder.WithGraph($"{Start}, {choice}", """{ "from": "start", "to": "ask" }""").Build();
        (Entity hero, Entity innkeeper) = _builder.Pair();

        _builder.Dialogue.Start(hero, innkeeper);

        _builder.Dialogue.IsInConversation.Should().BeFalse();
    }

    [Fact]
    public void EndingAConversationStopsItsGraph()
    {
        string after = """{ "$type": "applyEffects", "id": "after", "effects": { "effects": [ { "$type": "fact", "fact": "Fact.Inn.Asked" } ] } }""";
        _builder.WithGraph($"{Start}, {Greeting}, {after}", """
            { "from": "start", "to": "hello" }, { "from": "hello", "to": "after" }
            """).Build();
        (Entity hero, Entity innkeeper) = _builder.Pair();
        _builder.Dialogue.Start(hero, innkeeper);

        _builder.Dialogue.End();
        _builder.Wait(3);

        _builder.Dialogue.IsInConversation.Should().BeFalse();
        _builder.Game.Facts.GetFact(Asked).Should().Be(0);
    }

    [Fact]
    public void TheConversationEndsWhenItsOwnerIsGone()
    {
        _builder.WithGraph($"{Start}, {Greeting}", """{ "from": "start", "to": "hello" }""").Build();
        (Entity hero, Entity innkeeper) = _builder.Pair();
        _builder.Dialogue.Start(hero, innkeeper);

        _builder.World.Destroy(innkeeper);
        _builder.Wait(0.25);

        _builder.Dialogue.IsInConversation.Should().BeFalse();
    }

    [Fact]
    public void TheStartConversationEffectTalksToTheTarget()
    {
        _builder.WithGraph($"{Start}, {Greeting}", """{ "from": "start", "to": "hello" }""").Build();
        (Entity hero, Entity innkeeper) = _builder.Pair();
        Effect talk = _builder.Read<Effect>("""{ "$type": "startConversation" }""");

        talk.Apply(_builder.Context(hero, innkeeper));

        _builder.Dialogue.IsInConversation.Should().BeTrue();
        _builder.Dialogue.Owner.Should().Be(innkeeper);
        _builder.Dialogue.Instigator.Should().Be(hero);
    }

    [Fact]
    public void BarksPickAFittingLineThatWasNotSaidLast()
    {
        _builder.WithFile("Barks.fvtable", """
            { "type": "bark", "rows": {
              "Greet": { "text": { "key": "Test.Evening", "text": "Evening." } },
              "Grumble": { "text": { "key": "Test.BusyNight", "text": "Busy night." }, "requiredTags": [ "State.Tired" ] },
              "Guard": { "text": { "key": "Test.MoveAlong", "text": "Move along." }, "identityTag": "Role.Guard" }
            } }
            """)
            .WithGraph($$"""{{Start}}, { "$type": "bark", "id": "bark", "barks": "Barks.fvtable" }, {{End}}""", """{ "from": "start", "to": "bark" }, { "from": "bark", "to": "end" }""")
            .Build();
        (Entity hero, Entity innkeeper) = _builder.Pair();
        _builder.World.Set(innkeeper, new OwnedTags([new Tag("State.Tired")]));
        List<BarkEvent> barks = _builder.Collect<BarkEvent>();

        for (int index = 0; index < 4; index++)
        {
            _builder.Dialogue.Start(hero, innkeeper);
            _builder.Wait(3.5);
        }

        List<string> texts = barks.Select(bark => bark.Text.Text).ToList();
        texts.Should().HaveCount(4).And.OnlyContain(text => text == "Evening." || text == "Busy night.");
        for (int index = 1; index < texts.Count; index++)
        {
            texts[index].Should().NotBe(texts[index - 1]);
        }

        barks.Should().OnlyContain(bark => bark.Speaker == innkeeper && bark.Duration == 3);
    }
}
