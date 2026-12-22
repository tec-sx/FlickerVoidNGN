using System;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Kits.Story.Tests;

public sealed class StoryKitTests
{
    [Fact]
    public void AQuestIsReadByItsFilesExtensionAndCountsTheObjectivesItNeeds()
    {
        using StoryKitTestsBuilder builder = new StoryKitTestsBuilder();
        builder.Build();

        QuestDefinition well = builder.Quest("Quest.Well");
        well.Objectives.Length.Should().Be(3);
        well.Needed.Should().Be(2, "the rope is optional");
        builder.Game.Texts.Get(in well.Name).Should().Be("The dry well");
        builder.Quests.GetState(well).Should().Be(QuestStateType.NotStarted);
    }

    [Fact]
    public void AQuestStartsAsItsConditionsPassAndIsTrackedWhenNoneIs()
    {
        using StoryKitTestsBuilder builder = new StoryKitTestsBuilder();
        builder.Build();
        builder.Settle();

        builder.SetFact("Heard.Well");
        builder.Settle();

        QuestDefinition well = builder.Quest("Quest.Well");
        builder.Quests.GetState(well).Should().Be(QuestStateType.Active);
        builder.Quests.Tracked.Should().BeSameAs(well);
        builder.Check("{ \"type\": \"questIs\", \"quest\": \"Quest.Well\", \"state\": \"active\" }").Should().BeTrue();
    }

    [Fact]
    public void ObjectivesAreDoneByTheirFactsAndEffectsAndTheQuestCompletesWithoutItsOptionalOne()
    {
        using StoryKitTestsBuilder builder = new StoryKitTestsBuilder();
        builder.Build();
        builder.SetFact("Heard.Well");
        builder.Settle();
        QuestDefinition well = builder.Quest("Quest.Well");

        builder.SetFact("Asked.Well");
        builder.Settle();
        builder.Quests.IsDone(well.Objectives[0]).Should().BeTrue();
        builder.Quests.GetState(well).Should().Be(QuestStateType.Active);
        builder.Apply("{ \"type\": \"completeObjective\", \"objective\": \"Quest.Well.Look\" }");
        builder.Settle();

        builder.Quests.GetState(well).Should().Be(QuestStateType.Completed);
        builder.Quests.IsDone(well.Objectives[2]).Should().BeFalse();
        builder.Fact("Well.Done").Should().BeTrue("its completion effects applied");
        builder.Quests.Tracked.Should().BeNull("no quest goes on");
    }

    [Fact]
    public void AnEffectStartsAQuestWhichFailsAsItsFailConditionsPass()
    {
        using StoryKitTestsBuilder builder = new StoryKitTestsBuilder();
        builder.Build();
        builder.Settle();

        builder.Apply("{ \"type\": \"startQuest\", \"quest\": \"Quest.Inn\" }");
        QuestDefinition inn = builder.Quest("Quest.Inn");
        builder.Quests.GetState(inn).Should().Be(QuestStateType.Active);
        builder.SetFact("Inn.Closed");
        builder.Settle();

        builder.Quests.GetState(inn).Should().Be(QuestStateType.Failed);
        builder.Check("{ \"type\": \"questIs\", \"quest\": \"Quest.Inn\", \"state\": \"failed\" }").Should().BeTrue();
    }

    [Fact]
    public void TheTrackedQuestMovesToOneStillGoingOnAsItEnds()
    {
        using StoryKitTestsBuilder builder = new StoryKitTestsBuilder();
        builder.Build();
        builder.Apply("{ \"type\": \"startQuest\", \"quest\": \"Quest.Inn\" }");
        builder.SetFact("Heard.Well");
        builder.Settle();
        builder.Apply("{ \"type\": \"trackQuest\", \"quest\": \"Quest.Well\" }");
        builder.Quests.Tracked.Should().BeSameAs(builder.Quest("Quest.Well"));

        builder.Apply("{ \"type\": \"failQuest\", \"quest\": \"Quest.Well\" }");

        builder.Quests.Tracked.Should().BeSameAs(builder.Quest("Quest.Inn"));
        builder.Quests.Events.AsSpan().Length.Should().BeGreaterThan(0);
    }

    [Fact]
    public void AQuestStartedEarlierInTheLogicIsToldToTheRestOfTheFrame()
    {
        using StoryKitTestsBuilder builder = new StoryKitTestsBuilder();
        builder.Build();
        builder.Settle();
        StartInn start = new StartInn(builder.Quests, builder.Quest("Quest.Inn"));
        builder.Game.Frame.Add(FramePhaseType.Logic, start, 0);

        builder.Frame();

        builder.Quests.Events.Count.Should().Be(2, "the kit clears its events at the start of the frame, not after the logic told them");
        builder.Quests.Events.AsSpan()[0].Type.Should().Be(QuestEventType.Started);
        builder.Quests.Events.AsSpan()[1].Type.Should().Be(QuestEventType.Tracked, "a quest started is tracked when none is");
    }

    /// <summary>Starts the inn's quest in the logic before the kit's turn, as an interaction's effect would.</summary>
    private sealed class StartInn : GameSystem
    {
        private readonly Quests _quests;
        private readonly QuestDefinition _inn;

        public StartInn(Quests quests, QuestDefinition inn)
            : base("start inn")
        {
            _quests = quests;
            _inn = inn;
        }

        public override void Update(in FrameTime time)
        {
            _quests.Start(_inn);
        }
    }

    [Fact]
    public void AFactSetWhileTheGameIsPausedStartsItsQuestAsTheGameGoesOn()
    {
        using StoryKitTestsBuilder builder = new StoryKitTestsBuilder();
        builder.Build();
        builder.Settle();

        builder.Game.Pauses.Set(builder.Game.Tags.Get("Pause.Page"), true);
        builder.Frame();
        builder.SetFact("Heard.Well");
        builder.Settle();
        QuestStateType paused = builder.Quests.GetState(builder.Quest("Quest.Well"));
        builder.Game.Pauses.Set(builder.Game.Tags.Get("Pause.Page"), false);
        builder.Settle();

        paused.Should().Be(QuestStateType.NotStarted);
        builder.Quests.GetState(builder.Quest("Quest.Well")).Should().Be(QuestStateType.Active);
    }

    [Fact]
    public void AnObjectiveOnSomethingThatIsNoFactIsDoneAsItComesTrue()
    {
        using StoryKitTestsBuilder builder = new StoryKitTestsBuilder();
        builder.Build();
        Entity player = builder.Game.Entities.Create();
        builder.Quests.Player = player;
        builder.Quests.Start(builder.Quest("Quest.Oath"));
        builder.Settle();

        builder.Game.EntityTags.Grant(player, builder.Game.Tags.Get("Status.Sworn"));
        builder.Settle();

        builder.Quests.GetState(builder.Quest("Quest.Oath")).Should().Be(QuestStateType.Completed);
    }

    [Fact]
    public void AnotherPlayerIsAskedAboutAtOnce()
    {
        using StoryKitTestsBuilder builder = new StoryKitTestsBuilder();
        builder.Build();
        Entity sworn = builder.Game.Entities.Create();
        builder.Game.EntityTags.Grant(sworn, builder.Game.Tags.Get("Status.Sworn"));
        builder.Quests.Start(builder.Quest("Quest.Oath"));
        builder.Settle();

        builder.Quests.Player = sworn;
        builder.Settle();

        builder.Quests.GetState(builder.Quest("Quest.Oath")).Should().Be(QuestStateType.Completed);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(99)]
    public void AnObjectiveTheQuestDoesNotHaveIsNotDone(int objective)
    {
        using StoryKitTestsBuilder builder = new StoryKitTestsBuilder();
        builder.Build();
        builder.SetFact("Heard.Well");
        builder.Settle();

        bool done = builder.Quests.CompleteObjective(builder.Quest("Quest.Well"), objective);

        done.Should().BeFalse();
    }

    [Fact]
    public void AnEffectCompletesAQuestWithItsObjectivesOpenAndAppliesWhatFollows()
    {
        using StoryKitTestsBuilder builder = new StoryKitTestsBuilder();
        builder.Build();
        builder.SetFact("Heard.Well");
        builder.Settle();

        builder.Apply("{ \"type\": \"completeQuest\", \"quest\": \"Quest.Well\" }");
        builder.Settle();

        QuestDefinition well = builder.Quest("Quest.Well");
        builder.Quests.GetState(well).Should().Be(QuestStateType.Completed);
        builder.Quests.IsDone(well.Objectives[0]).Should().BeFalse();
        builder.Fact("Well.Done").Should().BeTrue();
        builder.Quests.Tracked.Should().BeNull("no other quest goes on");
    }

    [Fact]
    public void AnObjectiveWithNoIdIsLeftOutAndTheRestIsPlayed()
    {
        StoryKitTestsBuilder builder = new StoryKitTestsBuilder();
        string quest = StoryKitTestsBuilder.Inn.Replace("\"objectives\": [", "\"objectives\": [ { \"text\": { \"key\": \"Lost\", \"text\": \"Lost\" } },", StringComparison.Ordinal);
        builder.Files.Add("Data/Inn.slquest", quest);
        builder.Build();
        builder.Apply("{ \"type\": \"startQuest\", \"quest\": \"Quest.Inn\" }");

        builder.SetFact("Inn.Paid");
        builder.Settle();

        QuestDefinition inn = builder.Quest("Quest.Inn");
        inn.Objectives.Should().ContainSingle();
        builder.Quests.GetState(inn).Should().Be(QuestStateType.Completed);
        builder.Warnings().Should().Contain("Data/Inn.slquest").And.Contain("'Lost' is left out, as it has no id");
        builder.Game.Dispose();
    }
}
