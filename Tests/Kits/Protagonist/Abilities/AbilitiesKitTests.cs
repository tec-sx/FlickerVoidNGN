using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Kits.Abilities.Tests;

public sealed class AbilitiesKitTests : IDisposable
{
    private const string Bow = "\"timeline\": \"Fox.Bow\"";

    private readonly AbilitiesKitTestsBuilder _builder = new AbilitiesKitTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AnAbilityIsSomebodysWhileAModifierGrantsItAtThatModifiersLevel()
    {
        _builder.Build();
        Entity fox = _builder.Find(AbilitiesKitTestsBuilder.Fox);
        List<AbilityDefinition> has = new List<AbilityDefinition>();
        _builder.Abilities.FindAll(fox, has);

        int first = _builder.Abilities.GetLevel(fox, _builder.Ability());
        _builder.SetPerk(2);
        int second = _builder.Abilities.GetLevel(fox, _builder.Ability());
        _builder.SetPerk(0);

        has.Should().HaveCount(2);
        first.Should().Be(1);
        second.Should().Be(2);
        _builder.Use().Should().BeFalse();
        _builder.Abilities.GetLevel(_builder.Find(AbilitiesKitTestsBuilder.Door), _builder.Ability()).Should().Be(0);
    }

    [Fact]
    public void WithNothingToPlayItIsDoneAtOnce()
    {
        _builder.Build();

        bool used = _builder.Use();

        used.Should().BeTrue();
        _builder.Counts().Should().Be("1 0 1 0");
        _builder.IsRunning().Should().BeFalse();
        _builder.Abilities.Events.AsSpan().ToArray().Select(item => item.Type).Should().Equal(AbilityEventType.Started, AbilityEventType.Ended);
    }

    [Theory]
    [InlineData("{ \"name\": \"Use\", \"time\": 0.25 }, ", "1 0 0 0")]
    [InlineData("", "0 0 0 0")]
    public void ATimelinesUseAppliesTheEffectsAndItsEndDoesWhenItHasNone(string events, string midway)
    {
        _builder.WithBow(events).WithAbility("Ability.Trick", Bow + ", \"ownedTags\": [ \"Status.Busy\" ]").Build();
        Entity fox = _builder.Find(AbilitiesKitTestsBuilder.Fox);

        _builder.Use();
        _builder.Run(5);
        string early = _builder.Counts();
        bool busy = _builder.Game.EntityTags.Has(fox, _builder.Tag("Status.Busy"));
        _builder.Run(13);
        string later = _builder.Counts();
        bool runs = _builder.IsRunning();
        _builder.Run(20);

        early.Should().Be("0 0 0 0");
        busy.Should().BeTrue();
        later.Should().Be(midway);
        runs.Should().BeTrue();
        _builder.Counts().Should().Be("1 0 1 0");
        _builder.IsRunning().Should().BeFalse();
        _builder.Game.EntityTags.Has(fox, _builder.Tag("Status.Busy")).Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneCutShortByItsUserOrByLosingItAppliesItsCancelEffectsAlone(bool lost)
    {
        _builder.WithAbility("Ability.Trick", Bow).Build();
        Entity fox = _builder.Find(AbilitiesKitTestsBuilder.Fox);
        _builder.Use();
        _builder.Run(4);

        if (lost)
        {
            _builder.SetPerk(0);
        }
        else
        {
            _builder.Abilities.Cancel(fox, _builder.Ability()).Should().BeTrue();
        }

        _builder.Run(40);

        _builder.Counts().Should().Be("0 0 0 1");
        _builder.Game.Animation.Timelines.Find(fox).Should().BeNull();
    }

    [Fact]
    public void ItsCostsAreTakenByItsLevelAndWhoCantPayCantUseIt()
    {
        _builder.WithAbility("Ability.Trick", "\"costs\": [ { \"attribute\": \"Body.Breath\", \"value\": -4, \"perLevel\": 1 } ]").Build();

        _builder.Use();
        float first = _builder.Breath();
        _builder.SetPerk(2);
        _builder.Use();
        float second = _builder.Breath();
        _builder.Use();
        string needs = _builder.Needs();
        bool used = _builder.Use();

        first.Should().Be(6);
        second.Should().Be(3);
        needs.Should().Be("Breath");
        used.Should().BeFalse();
        _builder.Breath().Should().Be(0);
        AbilityEvent refused = _builder.Abilities.Events.AsSpan()[^1];
        refused.Type.Should().Be(AbilityEventType.Refused);
        refused.Needs.Text.Should().Be("Breath");
    }

    [Fact]
    public void ItsUsesAreSpentUntilTheirEventAndItsHoursUntilTheWorldsClockSaysSo()
    {
        _builder.WithAbility("Ability.Trick", "\"uses\": 2, \"usesBack\": \"Person.Rested\"").WithAbility("Ability.Other", "\"hours\": 8").Build();
        Entity fox = _builder.Find(AbilitiesKitTestsBuilder.Fox);

        _builder.Use();
        int left = _builder.Abilities.GetUsesLeft(fox, _builder.Ability());
        _builder.Use();
        string spent = _builder.Needs();
        _builder.Tell("Person.Rested");
        _builder.Run(2);
        _builder.Use("Ability.Other");
        for (int i = 0; i < 50; i++)
        {
            _builder.Game.Engine.Time.Advance(TimeSpan.FromHours(10));
            _builder.Game.RunFrame();
        }

        string waits = _builder.Needs("Ability.Other");
        _builder.Game.Clock.Advance(8.1f);

        left.Should().Be(1);
        spent.Should().Be("No uses left");
        _builder.Needs().Should().Be("yes");
        waits.Should().Be("Not yet", "a real second is no hour of the world");
        _builder.Needs("Ability.Other").Should().Be("yes");
    }

    [Fact]
    public void ARestTakenWhileTheGameIsPausedGivesUsesBackOnce()
    {
        _builder.WithAbility("Ability.Trick", "\"uses\": 1, \"usesBack\": \"Person.Rested\"").Build();
        _builder.Use();
        _builder.Game.Pauses.Set(_builder.Tag("Ready"), true);

        _builder.Tell("Person.Rested");
        _builder.Run(3);

        _builder.Needs().Should().Be("yes");
    }

    [Theory]
    [InlineData("\"needsTarget\": true, \"range\": 1", "Too far")]
    [InlineData("\"needsTarget\": true, \"range\": 3", "yes")]
    [InlineData("\"requires\": { \"conditions\": [ { \"type\": \"fact\", \"fact\": \"Ready\" } ], \"needs\": { \"key\": \"a\", \"text\": \"Be ready\" } }", "Be ready")]
    public void ItSaysWhatItNeeds(string fields, string needs)
    {
        _builder.WithAbility("Ability.Trick", fields).Build();

        _builder.Needs().Should().Be(needs);
    }

    [Theory]
    [InlineData(5, "1 0 1 0")]
    [InlineData(90, "0 1 0 0")]
    public void ItsCheckIsRolledOnceItIsPaidFor(int difficulty, string counts)
    {
        _builder.WithFile("Data/Check.sldata", "{ \"type\": \"check\", \"id\": \"Trick.Check\", \"attribute\": \"Body.Breath\", \"difficulty\": " + difficulty + ", \"again\": \"always\" }")
            .WithAbility("Ability.Trick", "\"requires\": { \"check\": \"Trick.Check\" }, \"costs\": [ { \"attribute\": \"Body.Breath\", \"value\": -3 } ]").Build();

        bool used = _builder.Use();

        used.Should().BeTrue();
        _builder.Counts().Should().Be(counts);
        _builder.Breath().Should().Be(7);
        _builder.Attributes.Checks.Events.Count.Should().Be(1);
    }

    [Theory]
    [InlineData("\"blocks\": [ \"Ability.Kind\" ]", "", 0, true)]
    [InlineData("\"tags\": [ \"Ability.Kind.Hands\" ]", ", \"cancels\": [ \"Ability.Kind.Hands\" ]", 1, false)]
    [InlineData("\"tags\": [ \"Ability.Kind.Hands\" ], \"blocks\": [ \"Ability.Kind\" ]", ", \"cancels\": [ \"Ability.Kind.Hands\" ]", 1, false)]
    [InlineData("\"tags\": [ \"Ability.Kind.Hands\" ]", "", 1, true)]
    public void OneThatRunsBlocksOthersOrIsCutShortByThem(string running, string other, int done, bool goesOn)
    {
        _builder.WithAbility("Ability.Trick", Bow + ", " + running).WithAbility("Ability.Other", "\"tags\": [ \"Ability.Kind.Feet\" ]" + other).Build();
        _builder.Use();
        _builder.Run(3);

        _builder.Use("Ability.Other");

        _builder.Fact("Other.Done").Should().Be(done);
        _builder.IsRunning().Should().Be(goesOn);
        _builder.Use().Should().Be(!goesOn, "one that runs isn't started twice");
    }

    [Fact]
    public void ThePlayersInputUsesItOnWhatTheGameChose()
    {
        _builder.WithAbility("Ability.Trick", "\"input\": \"Input.Trick\", \"needsTarget\": true").Build();

        _builder.Hold(true);
        _builder.Hold(false);
        string with = _builder.Counts();
        _builder.Abilities.PlayerTarget = _builder.Find(AbilitiesKitTestsBuilder.Door);
        _builder.Hold(true);
        _builder.Run(5);

        with.Should().Be("0 0 0 0");
        _builder.Counts().Should().Be("1 0 1 0");
    }

    [Theory]
    [InlineData("\"timeline\": \"\"", "1 0 0 0", "1 0 1 0")]
    [InlineData(Bow, "0 0 0 0", "0 0 1 0")]
    public void AHeldOneGoesOnUntilItsInputIsLetGo(string fields, string held, string after)
    {
        _builder.WithAbility("Ability.Trick", "\"input\": \"Input.Trick\", \"hold\": true, " + fields).Build();

        _builder.Hold(true);
        _builder.Run(5);
        string during = _builder.Counts();
        bool runs = _builder.IsRunning();
        _builder.Hold(false);
        _builder.Run(2);

        during.Should().Be(held);
        runs.Should().BeTrue();
        _builder.IsRunning().Should().BeFalse();
        _builder.Counts().Should().Be(after);
    }

    [Theory]
    [InlineData("Person.Rested", "0 0 0 0")]
    [InlineData("Person.Hit.Hard", "1 0 1 0")]
    public void OneWithATriggerIsUsedByItselfAsItsPersonIsTold(string told, string counts)
    {
        _builder.WithAbility("Ability.Trick", "\"trigger\": \"Person.Hit\"").Build();

        _builder.Tell(told);
        _builder.Run(5);

        _builder.Counts().Should().Be(counts);
    }

    [Fact]
    public void RulesAskAndUseAbilities()
    {
        _builder.WithAbility("Ability.Trick", Bow).Build();

        bool has = _builder.Ask("{ \"type\": \"hasAbility\", \"ability\": \"Ability.Trick\" }");
        bool higher = _builder.Ask("{ \"type\": \"hasAbility\", \"ability\": \"Ability.Trick\", \"level\": 2 }");
        bool before = _builder.Ask("{ \"type\": \"canUseAbility\", \"ability\": \"Ability.Trick\" }");
        _builder.Do("{ \"type\": \"useAbility\", \"ability\": \"Ability.Trick\" }");
        bool during = _builder.Ask("{ \"type\": \"canUseAbility\", \"ability\": \"Ability.Trick\" }");
        _builder.Do("{ \"type\": \"cancelAbility\", \"ability\": \"Ability.Trick\" }");

        has.Should().BeTrue();
        higher.Should().BeFalse();
        before.Should().BeTrue();
        during.Should().BeFalse();
        _builder.Counts().Should().Be("0 0 0 1");
    }

    [Fact]
    public void ASaveWaitsForThePlayersAbilityAndKeepsWhatIsSpent()
    {
        _builder.WithAbility("Ability.Trick", Bow + ", \"uses\": 3").WithAbility("Ability.Other", "\"hours\": 8").Build();
        _builder.Use();
        _builder.Use("Ability.Other");
        _builder.Game.Saves.Write("Quick", SaveKindType.Quick);
        _builder.Run(3);
        int during = _builder.Game.Saves.List().Length;
        _builder.Run(60);
        _builder.Game.Saves.Write("Quick", SaveKindType.Quick);
        _builder.Run();

        _builder.Use();
        _builder.Game.Clock.Advance(20);
        string problem;
        _builder.Game.Saves.Load("Quick", out problem).Should().BeTrue(problem);
        _builder.Run(2);

        during.Should().Be(0);
        _builder.IsRunning().Should().BeFalse();
        _builder.Abilities.GetUsesLeft(_builder.Find(AbilitiesKitTestsBuilder.Fox), _builder.Ability()).Should().Be(2);
        _builder.Needs("Ability.Other").Should().Be("Not yet");
    }

    [Theory]
    [InlineData(1, "Dog.Done", "1 0 1 0")]
    [InlineData(0, "Dog.Failed", "0 0 0 0")]
    public void ATreesAgentUsesItOnItsTarget(int level, string state, string counts)
    {
        _builder.WithAbility("Ability.Trick", Bow)
            .WithFile("Dog.slstates", "{ \"states\": [ { \"name\": \"Dog.Trick\", \"tasks\": [ { \"type\": \"useAbility\", \"ability\": \"Ability.Trick\" } ], "
                + "\"transitions\": [ { \"on\": \"succeeded\", \"to\": \"Dog.Done\" }, { \"on\": \"failed\", \"to\": \"Dog.Failed\" } ] }, "
                + "{ \"name\": \"Dog.Done\", \"tasks\": [ { \"type\": \"wait\", \"seconds\": 100 } ] }, { \"name\": \"Dog.Failed\", \"tasks\": [ { \"type\": \"wait\", \"seconds\": 100 } ] } ] }").Build();
        _builder.SetPerk(level);
        Entity fox = _builder.Find(AbilitiesKitTestsBuilder.Fox);

        _builder.Game.Behaviour.Add(fox, _builder.Game.Behaviour.LoadTree("Dog.slstates"));
        _builder.Run(5);
        bool runs = _builder.IsRunning();
        _builder.Run(50);

        runs.Should().Be(level > 0);
        _builder.Game.Behaviour.IsIn(fox, _builder.Tag(state)).Should().BeTrue();
        _builder.Counts().Should().Be(counts);
    }

    [Fact]
    public void AnotherPersonPlayedSetsTheSavesFreeOfTheFirstOnesAbility()
    {
        _builder.WithAbility("Ability.Trick", Bow).Build();
        _builder.Use();
        _builder.Run();

        _builder.Game.Player = _builder.Find(AbilitiesKitTestsBuilder.Door);
        _builder.Run();
        _builder.Game.Saves.Write("Quick", SaveKindType.Quick);
        _builder.Run();

        _builder.IsRunning().Should().BeTrue();
        _builder.Game.Saves.List().Should().HaveCount(1);
    }

    [Fact]
    public void ATimelineTheSetupHasNotLeavesTheEffectsAtOnce()
    {
        _builder.WithAbility("Ability.Trick", "\"timeline\": \"Fox.Fly\"").Build();

        _builder.Use();

        _builder.Counts().Should().Be("1 0 1 0");
        _builder.Told().Should().Contain("no timeline Fox.Fly").And.Contain("Ability.Trick");
    }

    [Fact]
    public void AFrameAndAUseAllocateNothing()
    {
        _builder.WithAbility("Ability.Trick", "\"ownedTags\": [ \"Status.Busy\" ], \"costs\": [ { \"attribute\": \"Body.Breath\", \"value\": 0.01 } ]").Build();
        AbilityDefinition ability = _builder.Ability();
        Entity fox = _builder.Find(AbilitiesKitTestsBuilder.Fox);
        _builder.Use();
        _builder.Run(20);

        long allocated = Allocations.Least(() =>
        {
            _builder.Abilities.Use(fox, ability, default);
            _builder.Run(2);
        });

        allocated.Should().Be(0);
    }
}
