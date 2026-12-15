using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Tests.Saves;

public class SaveManagerTests
{
    [Fact]
    public void ASaveIsWrittenAtTheFramesEndWithEverySection()
    {
        using SaveManagerTestsBuilder builder = new SaveManagerTestsBuilder();
        SaveManager saves = builder.Build();
        SaveManagerTestsBuilder.CounterSection quests = new SaveManagerTestsBuilder.CounterSection("quests", 1);
        saves.Register(quests);
        quests.Value = 7;

        bool asked = saves.Write("Save1", SaveKindType.Manual);
        bool writtenAtOnce = builder.Folder.Exists("Save1.slsave");
        saves.Update();

        asked.Should().BeTrue();
        writtenAtOnce.Should().BeFalse();
        builder.Folder.Exists("Save1.slsave").Should().BeTrue();
        saves.Events.Length.Should().Be(1);
        saves.Events[0].Type.Should().Be(SaveEventType.Written);
        saves.Events[0].Slot.Should().Be("Save1");
    }

    [Fact]
    public void LoadingLaysEverySectionBackAtTheFramesEnd()
    {
        using SaveManagerTestsBuilder builder = new SaveManagerTestsBuilder();
        SaveManager saves = builder.Build();
        SaveManagerTestsBuilder.CounterSection quests = new SaveManagerTestsBuilder.CounterSection("quests", 3);
        saves.Register(quests);
        quests.Value = 7;
        saves.PlaySeconds = 125;
        saves.Write("Quick", SaveKindType.Quick);
        saves.Update();
        quests.Value = 9;
        saves.PlaySeconds = 300;

        bool found = saves.Load("Quick", out string problem);
        int beforeTheFramesEnd = quests.Value;
        saves.Update();

        found.Should().BeTrue();
        problem.Should().BeEmpty();
        beforeTheFramesEnd.Should().Be(9);
        quests.Value.Should().Be(7);
        quests.ReadVersion.Should().Be(3);
        saves.PlaySeconds.Should().Be(125);
        saves.Events[0].Type.Should().Be(SaveEventType.Loaded);
    }

    [Fact]
    public void ASectionTheSaveLacksStartsAgainAndOneNobodyRegisteredIsSkipped()
    {
        using SaveManagerTestsBuilder builder = new SaveManagerTestsBuilder();
        SaveManager before = builder.Build();
        SaveManagerTestsBuilder.CounterSection oldPart = new SaveManagerTestsBuilder.CounterSection("gone", 1);
        SaveManagerTestsBuilder.CounterSection kept = new SaveManagerTestsBuilder.CounterSection("quests", 1);
        before.Register(oldPart);
        before.Register(kept);
        kept.Value = 4;
        before.Write("Save1", SaveKindType.Manual);
        before.Update();
        SaveManager after = builder.Build();
        SaveManagerTestsBuilder.CounterSection quests = new SaveManagerTestsBuilder.CounterSection("quests", 1);
        SaveManagerTestsBuilder.CounterSection newPart = new SaveManagerTestsBuilder.CounterSection("crafting", 1);
        after.Register(quests);
        after.Register(newPart);
        newPart.Value = 3;

        after.Load("Save1", out string problem);
        after.Update();

        quests.Value.Should().Be(4);
        newPart.WasReset.Should().BeTrue();
        newPart.Value.Should().Be(0);
    }

    [Fact]
    public void ASaveMadeByANewerGameIsNotLoaded()
    {
        using SaveManagerTestsBuilder builder = new SaveManagerTestsBuilder();
        SaveManager newer = builder.Build();
        newer.Register(new SaveManagerTestsBuilder.CounterSection("quests", 2));
        newer.Write("Save1", SaveKindType.Manual);
        newer.Update();
        SaveManager older = builder.Build();
        SaveManagerTestsBuilder.CounterSection quests = new SaveManagerTestsBuilder.CounterSection("quests", 1);
        older.Register(quests);

        bool loaded = older.Load("Save1", out string problem);

        loaded.Should().BeFalse();
        problem.Should().Contain("quests");
    }

    [Fact]
    public void AMissingOrBrokenSaveIsAProblem()
    {
        using SaveManagerTestsBuilder builder = new SaveManagerTestsBuilder();
        builder.Folder.Add("Broken.slsave", "not a save");
        SaveManager saves = builder.Build();

        bool missing = saves.Load("Nothing", out string missingProblem);
        bool broken = saves.Load("Broken", out string brokenProblem);

        missing.Should().BeFalse();
        missingProblem.Should().Contain("Nothing");
        broken.Should().BeFalse();
        brokenProblem.Should().Contain("Broken");
    }

    [Fact]
    public void TheListShowsTheSavesNewestFirstWithWhatTheyAreAbout()
    {
        using SaveManagerTestsBuilder builder = new SaveManagerTestsBuilder();
        SaveManager saves = builder.Build();
        saves.About = "The cellar key";
        saves.Scene = "Scenes/Inn.slscene";
        saves.PlaySeconds = 60;
        saves.Write("Save1", SaveKindType.Manual);
        saves.Update();
        Thread.Sleep(2);
        saves.About = "Upstairs";
        saves.PlaySeconds = 90;
        saves.Write("Auto", SaveKindType.Automatic);
        saves.Update();
        SaveInfo[] list = new SaveInfo[4];

        int count = saves.List(list);

        count.Should().Be(2);
        list[0].Slot.Should().Be("Auto");
        list[0].Kind.Should().Be(SaveKindType.Automatic);
        list[0].About.Should().Be("Upstairs");
        list[0].PlaySeconds.Should().Be(90);
        list[1].Slot.Should().Be("Save1");
        list[1].Scene.Should().Be("Scenes/Inn.slscene");
        list[1].Written.Should().BeBefore(list[0].Written);
    }

    [Fact]
    public void WhileSomethingHoldsSavingOffNothingIsWritten()
    {
        using SaveManagerTestsBuilder builder = new SaveManagerTestsBuilder();
        Tag cutscene = builder.Tags.Declare("Hold.Cutscene");
        Tag dialogue = builder.Tags.Declare("Hold.Dialogue");
        SaveManager saves = builder.Build();

        saves.Hold(cutscene, true);
        saves.Hold(dialogue, true);
        saves.Hold(cutscene, false);
        bool refused = saves.Write("Save1", SaveKindType.Manual);
        bool canWhileTalking = saves.CanSave;
        saves.Hold(dialogue, false);

        refused.Should().BeFalse();
        canWhileTalking.Should().BeFalse();
        saves.CanSave.Should().BeTrue();
    }

    [Fact]
    public void DeletingASaveRemovesItsFile()
    {
        using SaveManagerTestsBuilder builder = new SaveManagerTestsBuilder();
        SaveManager saves = builder.Build();
        saves.Write("Save1", SaveKindType.Manual);
        saves.Update();

        saves.Delete("Save1");

        builder.Folder.Exists("Save1.slsave").Should().BeFalse();
        saves.List(new SaveInfo[2]).Should().Be(0);
    }

    [Fact]
    public void ASlotIsAPlainFileName()
    {
        using SaveManagerTestsBuilder builder = new SaveManagerTestsBuilder();
        SaveManager saves = builder.Build();

        Action write = () => saves.Write("../Save1", SaveKindType.Manual);

        write.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ANewGameStartsEverySectionAgain()
    {
        using SaveManagerTestsBuilder builder = new SaveManagerTestsBuilder();
        SaveManager saves = builder.Build();
        SaveManagerTestsBuilder.CounterSection quests = new SaveManagerTestsBuilder.CounterSection("quests", 1);
        saves.Register(quests);
        quests.Value = 5;
        saves.PlaySeconds = 30;

        saves.Reset();

        quests.Value.Should().Be(0);
        saves.PlaySeconds.Should().Be(0);
    }
}
