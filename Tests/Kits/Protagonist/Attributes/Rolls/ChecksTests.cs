using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Attributes.Rolls;

namespace Straylight.Kits.Attributes.Tests.Rolls;

public sealed class ChecksTests : IDisposable
{
    private const string Lock = "\"attribute\": \"Skill.Perception\", \"against\": \"Lock.Difficulty\", \"difficulty\": 6";

    private readonly AttributesKitTestsBuilder _builder = new AttributesKitTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void WithNoDiceACheckIsAThresholdAndNothingOfItIsKept(int difficulty, bool passes)
    {
        _builder.WithCheck("Check.Lock", "\"attribute\": \"Skill.Perception\", \"dice\": 0, \"difficulty\": " + difficulty).Build();
        RuleContext context = _builder.Context;

        CheckResult result = _builder.Roll("Check.Lock");

        result.Passed.Should().Be(passes);
        result.Attempt.Should().Be(0);
        _builder.Checks.GetState(_builder.Check("Check.Lock"), in context).Should().Be(CheckStateType.Untried);
        _builder.Checks.GetOdds(_builder.Check("Check.Lock"), in context).Should().Be(passes ? 1 : 0);
        _builder.Checks.Events.Count.Should().Be(0);
    }

    [Fact]
    public void TheTargetsOwnNumberIsAddedToTheDifficultyAndTheBonusesThatHoldToTheRoller()
    {
        _builder.WithCheck("Check.Lock", Lock + ", \"bonuses\": [ { \"name\": { \"key\": \"a\", \"text\": \"Tavern\" }, \"value\": 3, \"conditions\": [ { \"type\": \"fact\", \"fact\": \"Place.Tavern\" } ] }, "
            + "{ \"name\": { \"key\": \"b\", \"text\": \"Eyes\" }, \"value\": 1 } ]").Build();
        RuleContext context = _builder.Context;
        List<BreakdownLine> brings = new List<BreakdownLine>();
        List<BreakdownLine> faces = new List<BreakdownLine>();

        _builder.Checks.Explain(_builder.Check("Check.Lock"), in context, brings);
        _builder.Checks.ExplainDifficulty(_builder.Check("Check.Lock"), in context, faces);
        CheckResult result = _builder.Roll("Check.Lock");

        result.Difficulty.Should().Be(11);
        result.Total.Should().Be(5 + result.Dice);
        brings.Where(line => line.State == BreakdownStateType.Counted).Sum(line => line.Value).Should().Be(5);
        brings.Single(line => line.State == BreakdownStateType.Asleep).Name.Text.Should().Be("Tavern");
        faces.Sum(line => line.Value).Should().Be(11);
    }

    [Fact]
    public void TheSameTryHasTheSameDiceWhateverIsRolledBeforeAndWhicheverSaveIsLoaded()
    {
        _builder.WithCheck("Check.Lock", Lock + ", \"again\": \"always\"").WithCheck("Check.Other", Lock + ", \"again\": \"always\"").Build();
        _builder.Save();
        int[] first = RollMany(8);

        _builder.Load();
        _builder.Roll("Check.Other");
        _builder.Game.Random.Get(_builder.Tag("Drink")).Next(0, 5);
        int[] second = RollMany(8);

        second.Should().Equal(first);
        first.Distinct().Count().Should().BeGreaterThan(1);
    }

    [Fact]
    public void AnotherGamesSeedRollsOtherDice()
    {
        using AttributesKitTestsBuilder other = new AttributesKitTestsBuilder();
        _builder.WithCheck("Check.Lock", Lock + ", \"again\": \"always\"").Build();
        other.WithCheck("Check.Lock", Lock + ", \"again\": \"always\"").WithSeed(99).Build();
        int[] theirs = new int[8];

        for (int i = 0; i < theirs.Length; i++)
        {
            theirs[i] = other.Roll("Check.Lock").Dice;
        }

        theirs.Should().NotEqual(RollMany(8));
    }

    [Theory]
    [InlineData("never", false, false)]
    [InlineData("better", false, true)]
    [InlineData("always", true, true)]
    public void AFailureIsRolledAgainAsTheCheckAllows(string again, bool atOnce, bool better)
    {
        _builder.WithCheck("Check.Lock", "\"attribute\": \"Skill.Perception\", \"difficulty\": 90, \"again\": \"" + again + "\"").Build();
        CheckDefinition check = _builder.Check("Check.Lock");
        RuleContext context = _builder.Context;

        CheckResult first = _builder.Roll("Check.Lock");
        bool canAtOnce = _builder.Checks.CanTry(check, in context);
        CheckResult second = _builder.Roll("Check.Lock");
        _builder.Sheets.Change(_builder.Sheet, _builder.Attribute("Skill.Perception"), 1);
        bool canBetter = _builder.Checks.CanTry(check, in context);

        first.Passed.Should().BeFalse();
        canAtOnce.Should().Be(atOnce);
        second.WasKept.Should().Be(!atOnce);
        canBetter.Should().Be(better);
    }

    [Fact]
    public void APassIsKeptAlsoThroughASaveUntilItIsForgotten()
    {
        _builder.WithCheck("Check.Lock", "\"attribute\": \"Skill.Perception\", \"difficulty\": 1").Build();
        CheckDefinition check = _builder.Check("Check.Lock");
        RuleContext context = _builder.Context;

        CheckResult first = _builder.Roll("Check.Lock");
        _builder.Save();
        _builder.Load();
        context = _builder.Context;
        CheckResult kept = _builder.Roll("Check.Lock");
        _builder.Checks.Forget(check, in context);
        CheckStateType forgotten = _builder.Checks.GetState(check, in context);
        CheckResult next = _builder.Roll("Check.Lock");

        first.Passed.Should().BeTrue();
        kept.Passed.Should().BeTrue();
        kept.WasKept.Should().BeTrue();
        forgotten.Should().Be(CheckStateType.Untried);
        next.WasKept.Should().BeFalse();
        next.Attempt.Should().Be(2);
    }

    [Fact]
    public void WithExtremesNothingIsSureAndTheOddsSayIt()
    {
        _builder.WithCheck("Check.Lock", "\"attribute\": \"Skill.Perception\", \"difficulty\": 90, \"extremes\": true")
            .WithCheck("Check.Other", "\"attribute\": \"Skill.Perception\", \"extremes\": true").Build();
        RuleContext context = _builder.Context;

        _builder.Checks.GetOdds(_builder.Check("Check.Lock"), in context).Should().BeApproximately(1 / 36f, 0.0001f);
        _builder.Checks.GetOdds(_builder.Check("Check.Other"), in context).Should().BeApproximately(35 / 36f, 0.0001f);
    }

    [Fact]
    public void TheOddsSayWhatAHigherNumberWouldGive()
    {
        _builder.WithCheck("Check.Lock", "\"attribute\": \"Skill.Stealth\", \"dice\": 1, \"sides\": 10, \"difficulty\": 8").Build();
        RuleContext context = _builder.Context;

        _builder.Checks.GetOdds(_builder.Check("Check.Lock"), in context).Should().BeApproximately(0.5f, 0.0001f);
        _builder.Checks.GetOdds(_builder.Check("Check.Lock"), in context, 2).Should().BeApproximately(0.7f, 0.0001f);
    }

    [Theory]
    [InlineData("1", "1", 1 - 0.5f * 0.5f)]
    [InlineData("1", "-1", 0.5f)]
    [InlineData("-1", "-1", 0.25f)]
    public void AdvantagesAreOneAtMostAndCancelEachOther(string first, string second, float odds)
    {
        _builder.WithCheck("Check.Lock", "\"attribute\": \"Skill.Perception\", \"dice\": 1, \"difficulty\": 8, \"bonuses\": [ { \"advantage\": " + first + " }, { \"advantage\": " + second + " } ]").Build();
        RuleContext context = _builder.Context;

        _builder.Checks.GetOdds(_builder.Check("Check.Lock"), in context).Should().BeApproximately(odds, 0.0001f);
    }

    [Fact]
    public void WhoeverHasNoSheetFailsAndIsTold()
    {
        _builder.WithCheck("Check.Lock", "\"difficulty\": 1").WithFox("\"inventory\": { \"items\": [ ] }").Build();

        _builder.Roll("Check.Lock").Passed.Should().BeFalse();

        _builder.Told().Should().Contain("'Fox' has no sheet");
    }

    [Fact]
    public void ACheckNoDataHasStaysShutAndIsToldOnce()
    {
        _builder.Build();
        RuleContext context = _builder.Context;

        bool can = _builder.Checks.CanTry(_builder.Tag("Check.Lock"), in context);
        bool passed = _builder.Checks.Roll(_builder.Tag("Check.Lock"), in context);

        can.Should().BeFalse();
        passed.Should().BeFalse();
        _builder.Told().Split("Check.Lock").Length.Should().Be(2);
    }

    [Fact]
    public void AModifierWithUsesEndsAfterThatManyChecksOfItsAttribute()
    {
        _builder.WithModifier("Modifier.Test", "\"uses\": 2, \"lines\": [ { \"attribute\": \"Skill.Perception\", \"value\": 3 } ]")
            .WithCheck("Check.Lock", Lock + ", \"again\": \"always\"").WithCheck("Check.Other", "\"attribute\": \"Skill.Stealth\"").Build();
        ModifierDefinition modifier = _builder.Modifier("Modifier.Test");
        _builder.Apply("Modifier.Test");

        _builder.Roll("Check.Lock");
        _builder.Roll("Check.Other");
        int after = _builder.Sheet.GetLevel(modifier);
        CheckResult second = _builder.Roll("Check.Lock");

        after.Should().Be(1);
        second.Total.Should().Be(7 + second.Dice);
        _builder.Sheet.GetLevel(modifier).Should().Be(0);
    }

    [Fact]
    public void WhatIsRolledIsToldWithItsResult()
    {
        _builder.WithCheck("Check.Lock", Lock).Build();
        long number = _builder.Game.RuleChanges.Number;

        CheckResult result = _builder.Roll("Check.Lock");

        CheckEvent told = _builder.Checks.Events.AsSpan()[0];
        told.Check.Should().Be(_builder.Tag("Check.Lock"));
        told.Roller.Should().Be(_builder.Find(AttributesKitTestsBuilder.Fox));
        told.Subject.Should().Be(_builder.Find(AttributesKitTestsBuilder.Door));
        told.Result.Should().Be(result);
        _builder.Game.RuleChanges.Number.Should().BeGreaterThan(number);
    }

    private int[] RollMany(int count)
    {
        int[] dice = new int[count];
        for (int i = 0; i < count; i++)
        {
            dice[i] = _builder.Roll("Check.Lock").Dice;
        }

        return dice;
    }
}
