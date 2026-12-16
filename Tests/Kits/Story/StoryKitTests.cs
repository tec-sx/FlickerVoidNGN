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
}
