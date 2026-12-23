using Straylight.Engine.Input;

namespace Straylight.Kits.Dialogue.Tests;

public sealed class DialogueKitTests
{
    [Fact]
    public void ASpeakerIsReadByItsFilesExtensionWithNoType()
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Build();

        SpeakerDefinition? mara;
        builder.Game.Definitions.TryGet<SpeakerDefinition>(builder.Game.Tags.Get("Speaker.Mara"), out mara).Should().BeTrue();
        builder.Game.Texts.Get(in mara!.Name).Should().Be("Mara");
        mara.Portrait.Should().Be("Portraits/Mara.png");
        builder.Game.Definitions.FindKindByExtension(DialogueKit.SpeakerExtension).Should().Be("speaker");
    }

    [Fact]
    public void TalkingShowsTheFirstLineInTheOwnersVoiceAndWaitsForThePlayer()
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Build();
        builder.Frame();

        builder.Talk();
        builder.Run(2);

        Conversations conversations = builder.Conversations;
        conversations.IsActive.Should().BeTrue();
        conversations.Owner.Should().Be(builder.Find(DialogueKitTestsBuilder.Mara));
        conversations.Instigator.Should().Be(builder.Find(DialogueKitTestsBuilder.Ada));
        conversations.HasLine.Should().BeTrue("a line waits for the player, the game being the player's pace");
        conversations.LineWaits.Should().BeTrue();
        builder.Said().Should().Be("Evening.");
        conversations.Speaker!.Id.Should().Be(builder.Game.Tags.Get("Speaker.Mara"), "a line with no speaker is the owner's");
        builder.Game.Input!.IsHeldContext(builder.Game.Tags.Get(DialogueKit.DialogueContext)).Should().BeTrue();
    }

    [Fact]
    public void AcceptGoesOnToTheChoicesAndALockedOneShowsWhy()
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Build();
        builder.Frame();
        builder.Talk();

        builder.Tap(Key.Enter);

        Conversations conversations = builder.Conversations;
        conversations.HasLine.Should().BeFalse();
        conversations.Choices.Length.Should().Be(3);
        conversations.Choices[0].IsAvailable.Should().BeTrue();
        conversations.Choices[1].IsAvailable.Should().BeFalse();
        Framework.Texts.LocalizedText reason = conversations.Choices[1].Reason;
        builder.Game.Texts.Get(in reason).Should().Be("Not enough money");
        conversations.Choose(1).Should().BeFalse("a locked option can't be taken");
    }

    [Fact]
    public void AChoiceAppliesItsEffectsAndFollowsItsOutputToTheEnd()
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Build();
        builder.Frame();
        builder.Talk();
        builder.Tap(Key.Enter);

        builder.Tap(Key.Number1);

        builder.Fact("Asked.Well").Should().BeTrue();
        builder.Said().Should().Be("Dry since spring.");
        builder.Conversations.Speaker!.Id.Should().Be(builder.Game.Tags.Get("Speaker.Mara"));
        builder.Tap(Key.Enter);
        builder.Frame();
        builder.Conversations.IsActive.Should().BeFalse();
        builder.Game.Input!.IsHeldContext(builder.Game.Tags.Get(DialogueKit.DialogueContext)).Should().BeFalse();
    }

    [Fact]
    public void ALineWithItsSecondsGoesOnByItself()
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Build();
        builder.Frame();
        builder.Talk();
        builder.Tap(Key.Enter);

        builder.Tap(Key.Number3);

        builder.Said().Should().Be("Goodbye.");
        builder.Conversations.Speaker!.Id.Should().Be(builder.Game.Tags.Get("Speaker.Ada"));
        builder.Conversations.LineWaits.Should().BeFalse();
        builder.Run(1.2f);
        builder.Conversations.IsActive.Should().BeFalse();
    }

    [Fact]
    public void BackLeavesTheConversationAndStopsItsGraph()
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Build();
        builder.Frame();
        builder.Talk();
        builder.Frame();

        builder.Tap(Key.Escape);

        builder.Conversations.IsActive.Should().BeFalse();
        builder.Conversations.HasLine.Should().BeFalse();
        builder.Game.Flow.Running.Length.Should().Be(0);
    }

    [Fact]
    public void ALineNamingNoSpeakerIsAProblemOfItsGraph()
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Files.Add("Flows/Bad.slflow", "{ \"nodes\": [ { \"id\": \"start\", \"type\": \"start\" }, "
            + "{ \"id\": \"a\", \"type\": \"line\", \"speaker\": \"Asked.Well\", \"text\": { \"key\": \"A\", \"text\": \"A\" } } ], "
            + "\"links\": [ { \"from\": \"start\", \"to\": \"a\" } ] }");
        builder.Build();

        Action reading = () => builder.Game.Flow.Load("Flows/Bad.slflow");

        reading.Should().Throw<Exception>().WithMessage("*Asked.Well*");
    }

    [Fact]
    public void AConversationMovesTheRulesNumberAsItStartsAndEnds()
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Build();
        builder.Frame();
        long start = builder.Game.RuleChanges.Number;

        builder.Talk();
        long talking = builder.Game.RuleChanges.Number;
        builder.Conversations.End();

        talking.Should().BeGreaterThan(start);
        builder.Game.RuleChanges.Number.Should().BeGreaterThan(talking);
    }

    [Fact]
    public void AChoiceWithEveryOptionLockedEndsTheConversation()
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Files.Add("Flows/Mara.slflow", """
            { "nodes": [ { "id": "start", "type": "start" },
                { "id": "ask", "type": "choice", "options": [ { "text": { "key": "Mara.Pay", "text": "Here." }, "conditions": [ { "type": "fact", "fact": "Ada.Rich" } ] } ] } ],
              "links": [ { "from": "start", "to": "ask" } ] }
            """);
        builder.Build();
        builder.Frame();

        builder.Talk();
        builder.Frame();

        builder.Conversations.IsActive.Should().BeFalse();
        builder.Conversations.Choices.Length.Should().Be(0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{ \"nodes\": 5 }")]
    public void AConversationThatCannotBeReadIsToldWithItsSceneAndNothingIsSaid(string? file)
    {
        DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Files.Delete("Flows/Mara.slflow");
        if (file is not null)
        {
            builder.Files.Add("Flows/Mara.slflow", file);
        }

        builder.Build();
        builder.Frame();
        string atStart = builder.Warnings();

        builder.Talk();
        string told = builder.Warnings();

        atStart.Should().Contain("Mara").And.Contain("Flows/Mara.slflow");
        told.Should().Contain("Mara has nothing to say");
        builder.Conversations.IsActive.Should().BeFalse();
        builder.Game.Dispose();
    }

    [Fact]
    public void AConversationEndsAsTheOneWhoStartedItIsGone()
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Build();
        builder.Frame();
        builder.Talk();

        builder.Game.Entities.Destroy(builder.Find(DialogueKitTestsBuilder.Ada));
        builder.Frame();

        builder.Conversations.IsActive.Should().BeFalse();
    }

    [Fact]
    public void ARuleAsksWhetherAConversationGoesOn()
    {
        const string Talking = "{ \"type\": \"inConversation\" }";
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Build();
        builder.Frame();

        bool before = builder.Check(Talking);
        builder.Talk();
        bool during = builder.Check(Talking);
        builder.Conversations.End();

        before.Should().BeFalse();
        during.Should().BeTrue();
        builder.Check(Talking).Should().BeFalse();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void AnOptionThatIsNotOfferedCannotBeChosen(int option)
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        builder.Build();
        builder.Frame();
        builder.Talk();
        bool duringTheLine = builder.Conversations.Choose(0);
        builder.Tap(Key.Enter);

        bool chosen = builder.Conversations.Choose(option);

        duringTheLine.Should().BeFalse("a line offers nothing");
        chosen.Should().BeFalse();
        builder.Conversations.Choices.Length.Should().Be(3);
    }

    [Theory]
    [InlineData(true, false, "Dry since spring.")]
    [InlineData(false, true, "Goodbye.")]
    [InlineData(false, false, "Dry since spring.")]
    public void AChoicesCheckSaysWhichOutputItGoesOnAt(bool passes, bool linked, string said)
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        string links = "\"links\": [";
        if (linked)
        {
            links += " { \"from\": \"ask\", \"output\": \"firstFailed\", \"to\": \"bye\" },";
        }

        FixedRoller roller = new FixedRoller();
        roller.Passes = passes;
        builder.Files.Change("Flows/Mara.slflow", WithCheck().Replace("\"links\": [", links, StringComparison.Ordinal));
        builder.Build();
        builder.Game.Rules.Checks = roller;
        builder.Frame();
        builder.Talk();
        builder.Tap(Key.Enter);
        Framework.Rules.Tag check = builder.Conversations.Choices[0].Check;

        builder.Tap(Key.Number1);

        check.Should().Be(builder.Game.Tags.Get("Ada.Rich"));
        roller.Rolls.Should().Be(1);
        builder.Said().Should().Be(said);
        builder.Fact("Asked.Well").Should().Be(passes);
    }

    [Fact]
    public void AChoiceWhoseCheckIsShutIsLockedAndSaysWhatItNeeds()
    {
        using DialogueKitTestsBuilder builder = new DialogueKitTestsBuilder();
        FixedRoller roller = new FixedRoller();
        roller.IsShut = true;
        builder.Files.Change("Flows/Mara.slflow", WithCheck());
        builder.Build();
        builder.Game.Rules.Checks = roller;
        builder.Frame();
        builder.Talk();

        builder.Tap(Key.Enter);

        builder.Conversations.Choices[0].IsAvailable.Should().BeFalse();
        builder.Conversations.Choices[0].Reason.Text.Should().Be("She has heard it");
    }

    private static string WithCheck()
    {
        return DialogueKitTestsBuilder.Conversation.Replace("\"text\": \"The well?\" },", "\"text\": \"The well?\" }, \"check\": \"Ada.Rich\", \"needs\": { \"key\": \"Mara.Heard\", \"text\": \"She has heard it\" },", StringComparison.Ordinal);
    }
}
