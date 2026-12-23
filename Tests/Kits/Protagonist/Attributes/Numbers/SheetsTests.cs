using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Attributes.Tests.Numbers;

public sealed class SheetsTests : IDisposable
{
    private readonly AttributesKitTestsBuilder _builder = new AttributesKitTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ANewSheetHasEveryAttributeAtItsStartAndItsOwnValuesOverThem()
    {
        _builder.Build();

        _builder.Get("Body.Health").Should().Be(80);
        _builder.Get("Skill.Perception").Should().Be(4);
        _builder.Sheet.Entity.Should().Be(_builder.Find(AttributesKitTestsBuilder.Fox));
        _builder.Sheets.Find(_builder.Find(AttributesKitTestsBuilder.Door))!.Get(_builder.Attribute("Lock.Difficulty")).Should().Be(5);
    }

    [Fact]
    public void AChangeOfTheBaseIsCutToTheRangeAndGivesWhatWasAdded()
    {
        _builder.Build();

        float added = _builder.Sheets.Change(_builder.Sheet, _builder.Attribute("Body.Health"), 50);
        float taken = _builder.Sheets.Change(_builder.Sheet, _builder.Attribute("Body.Health"), -500);

        added.Should().Be(20);
        taken.Should().Be(-100);
        _builder.Get("Body.Health").Should().Be(0);
    }

    [Fact]
    public void WhatAddsIsSummedThenMultipliedAndTheLastThingSetWinsOverBoth()
    {
        _builder.WithModifier("Modifier.Test", "\"lines\": [ { \"attribute\": \"Skill.Stealth\", \"op\": \"times\", \"value\": 2 }, { \"attribute\": \"Skill.Stealth\", \"value\": 1 } ]")
            .WithModifier("Modifier.Other", "\"lines\": [ { \"attribute\": \"Skill.Stealth\", \"op\": \"set\", \"value\": 9 } ]")
            .WithModifier("Modifier.Bold", "\"lines\": [ { \"attribute\": \"Skill.Stealth\", \"op\": \"set\", \"value\": 7 } ]").Build();

        _builder.Apply("Modifier.Test");
        float worked = _builder.Get("Skill.Stealth");
        _builder.Apply("Modifier.Other");
        _builder.Apply("Modifier.Bold");

        worked.Should().Be(6);
        _builder.Get("Skill.Stealth").Should().Be(7);
        _builder.Explain("Skill.Stealth").Select(line => line.State).Should().Equal(
            BreakdownStateType.Overridden, BreakdownStateType.Overridden, BreakdownStateType.Overridden, BreakdownStateType.Overridden, BreakdownStateType.Counted);
    }

    [Theory]
    [InlineData("nearest", 4)]
    [InlineData("down", 3)]
    [InlineData("up", 4)]
    [InlineData("none", 3.5f)]
    public void TheValueIsMadeWholeAsItsAttributeSays(string rounding, float value)
    {
        _builder.WithAttribute("Skill.Stealth", "Stealth", "\"most\": 10, \"rounding\": \"" + rounding + "\"")
            .WithModifier("Modifier.Test", "\"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 1.5 } ]").Build();

        _builder.Apply("Modifier.Test");

        _builder.Get("Skill.Stealth").Should().Be(value);
    }

    [Fact]
    public void AMostTakenFromAnotherAttributeFollowsIt()
    {
        _builder.WithModifier("Modifier.Test", "\"lines\": [ { \"attribute\": \"Body.MostHealth\", \"value\": -50 } ]").Build();

        _builder.Apply("Modifier.Test");
        float hurt = _builder.Get("Body.Health");
        _builder.Sheets.Remove(_builder.Sheet, _builder.Modifier("Modifier.Test"), default);

        hurt.Should().Be(50);
        _builder.Get("Body.Health").Should().Be(80);
        _builder.Sheet.GetMost(_builder.Attribute("Body.Health")).Should().Be(100);
    }

    [Fact]
    public void ANumberWorkedOutFromOthersFollowsThemAndIsNeverSet()
    {
        _builder.Build();

        float before = _builder.Get("Body.Carry");
        _builder.Sheets.Change(_builder.Sheet, _builder.Attribute("Skill.Strength"), 1);
        _builder.Sheets.Set(_builder.Sheet, _builder.Attribute("Body.Carry"), 5);

        before.Should().Be(100);
        _builder.Get("Body.Carry").Should().Be(125);
        _builder.Told().Should().Contain("Body.Carry");
    }

    [Fact]
    public void AttributesWorkedOutFromEachOtherAreToldAndTheRingIsBroken()
    {
        _builder.WithAttribute("Skill.Stealth", "Stealth", "\"offset\": 1, \"from\": [ { \"attribute\": \"Skill.Charisma\" } ]")
            .WithAttribute("Skill.Charisma", "Charisma", "\"offset\": 2, \"from\": [ { \"attribute\": \"Skill.Stealth\" } ]").Build();

        _builder.Told().Should().Contain("is worked out from itself");
        (_builder.Get("Skill.Stealth") + _builder.Get("Skill.Charisma")).Should().BeGreaterThan(2);
    }

    [Fact]
    public void TakingAModifierAwayGivesBackExactlyTheValueBefore()
    {
        _builder.WithAttribute("Skill.Stealth", "Stealth", "\"most\": 10, \"rounding\": \"none\"")
            .WithModifier("Modifier.Test", "\"lines\": [ { \"attribute\": \"Skill.Stealth\", \"op\": \"times\", \"value\": 0.3 }, { \"attribute\": \"Skill.Stealth\", \"value\": 0.1 } ]").Build();

        _builder.Apply("Modifier.Test");
        int removed = _builder.Sheets.Remove(_builder.Sheet, _builder.Modifier("Modifier.Test"), default);

        removed.Should().Be(1);
        _builder.Get("Skill.Stealth").Should().Be(2);
        _builder.Sheet.GetLevel(_builder.Modifier("Modifier.Test")).Should().Be(0);
    }

    [Fact]
    public void AModifierAppliedAgainBySomethingGainsALevelUpToItsMostAndByAnotherCountsBeside()
    {
        _builder.WithModifier("Modifier.Test", "\"levels\": 2, \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 1, \"perLevel\": 2 } ]").Build();

        _builder.Apply("Modifier.Test", "Item.Coat");
        float first = _builder.Get("Skill.Stealth");
        _builder.Apply("Modifier.Test", "Item.Coat");
        _builder.Apply("Modifier.Test", "Item.Coat");
        float most = _builder.Get("Skill.Stealth");
        _builder.Apply("Modifier.Test", "Item.Ring");

        first.Should().Be(3);
        most.Should().Be(5);
        _builder.Get("Skill.Stealth").Should().Be(6);
        _builder.Sheets.Remove(_builder.Sheet, null, _builder.Tag("Item.Coat")).Should().Be(1);
        _builder.Get("Skill.Stealth").Should().Be(3);
        _builder.Apply("Modifier.Test", "Item.Ring", 2);
        _builder.Sheet.GetLevel(_builder.Modifier("Modifier.Test")).Should().Be(2);
    }

    [Fact]
    public void OfAGroupOnlyTheGreatestGainAndTheGreatestLossCount()
    {
        _builder.WithModifier("Modifier.Test", "\"group\": \"Drink\", \"lines\": [ { \"attribute\": \"Skill.Charisma\", \"value\": 2 }, { \"attribute\": \"Skill.Perception\", \"value\": -1 } ]")
            .WithModifier("Modifier.Other", "\"group\": \"Drink\", \"lines\": [ { \"attribute\": \"Skill.Charisma\", \"value\": 1 }, { \"attribute\": \"Skill.Charisma\", \"value\": -1 }, { \"attribute\": \"Skill.Perception\", \"value\": -1 } ]").Build();

        _builder.Apply("Modifier.Test");
        _builder.Apply("Modifier.Other");

        _builder.Get("Skill.Charisma").Should().Be(6);
        _builder.Get("Skill.Perception").Should().Be(3);
        List<BreakdownLine> lines = _builder.Explain("Skill.Perception");
        lines.Count(line => line.State == BreakdownStateType.Outdone).Should().Be(1);
    }

    [Fact]
    public void AModifierSleepsWhileItsConditionsFailAndWakesAsTheyHold()
    {
        _builder.WithModifier("Modifier.Test", "\"while\": [ { \"type\": \"fact\", \"fact\": \"Place.Tavern\" } ], \"tags\": [ \"Status.Bold\" ], \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 1 } ]").Build();
        Entity fox = _builder.Find(AttributesKitTestsBuilder.Fox);

        _builder.Apply("Modifier.Test");
        float asleep = _builder.Get("Skill.Stealth");
        bool taggedAsleep = _builder.Game.EntityTags.Has(fox, _builder.Tag("Status.Bold"));
        _builder.Do("{ \"type\": \"setFact\", \"fact\": \"Place.Tavern\" }");
        _builder.Run();
        float awake = _builder.Get("Skill.Stealth");
        bool taggedAwake = _builder.Game.EntityTags.Has(fox, _builder.Tag("Status.Bold"));
        _builder.Sheets.Remove(_builder.Sheet, _builder.Modifier("Modifier.Test"), default);

        asleep.Should().Be(2);
        taggedAsleep.Should().BeFalse();
        awake.Should().Be(3);
        taggedAwake.Should().BeTrue();
        _builder.Game.EntityTags.Has(fox, _builder.Tag("Status.Bold")).Should().BeFalse();
    }

    [Fact]
    public void AConditionOnTheSheetsOwnNumberIsMetAtOnceAndALinesOwnSleepsThatLineAlone()
    {
        _builder.Build();
        Entity fox = _builder.Find(AttributesKitTestsBuilder.Fox);

        _builder.Sheets.Change(_builder.Sheet, _builder.Attribute("Body.Intoxication"), 30);

        _builder.Get("Skill.Perception").Should().Be(2);
        _builder.Get("Skill.Charisma").Should().Be(5);
        _builder.Game.EntityTags.Has(fox, _builder.Tag("Status.Drunk")).Should().BeTrue();
        _builder.Sheets.Change(_builder.Sheet, _builder.Attribute("Body.Intoxication"), -10);
        _builder.Get("Skill.Perception").Should().Be(4);
        _builder.Game.EntityTags.Has(fox, _builder.Tag("Status.Drunk")).Should().BeFalse();
    }

    [Fact]
    public void AModifierThatTakesAwayWhatItWaitsForIsToldOnce()
    {
        _builder.WithModifier("Modifier.Test", "\"while\": [ { \"type\": \"attribute\", \"attribute\": \"Skill.Stealth\", \"value\": 2 } ], \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": -1 } ]").Build();

        _builder.Apply("Modifier.Test");
        _builder.Run(5);

        _builder.Told().Split("without end").Length.Should().Be(2);
    }

    [Fact]
    public void ACoatCountsWhileItIsWornAlsoInAPausedGame()
    {
        _builder.Build();
        _builder.Game.Pauses.Set(_builder.Tag("Slot.Coat"), true);
        Entity fox = _builder.Find(AttributesKitTestsBuilder.Fox);

        _builder.Inventory.Inventories.Equip(fox, _builder.Inventory.Inventories.FindItem(_builder.Tag("Item.Coat"))!);
        _builder.Run();

        _builder.Get("Skill.Charisma").Should().Be(6);
        List<ModifierDefinition> given = new List<ModifierDefinition>();
        _builder.Sheets.FindBySource(_builder.Tag("Item.Coat"), given);
        given.Should().Equal(_builder.Modifier("Modifier.Coat"));
    }

    [Fact]
    public void AStandingModifierIsOnEveryKeptSheetAndOnNoOtherAndIsNeverTakenAway()
    {
        _builder.Build();
        ModifierDefinition coat = _builder.Modifier("Modifier.Coat");

        int removed = _builder.Sheets.Remove(_builder.Sheet, null, _builder.Tag("Item.Coat"));

        removed.Should().Be(0);
        _builder.Sheet.GetLevel(coat).Should().Be(1);
        _builder.Sheets.Find(_builder.Tag("Person.Raven"))!.GetLevel(coat).Should().Be(1);
        _builder.Sheets.Find(_builder.Find(AttributesKitTestsBuilder.Door))!.GetLevel(coat).Should().Be(0);
    }

    [Theory]
    [InlineData("Person.Rested", false)]
    [InlineData("Person.Hit", true)]
    [InlineData("Person.Hit.Hard", true)]
    public void AModifierEndsOnThePersonEventItNamesOrOneUnderIt(string told, bool ends)
    {
        _builder.WithModifier("Modifier.Test", "\"endsOn\": \"Person.Hit\", \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 1 } ]").Build();
        _builder.Apply("Modifier.Test");

        _builder.Sheets.Tell(_builder.Sheet, _builder.Tag(told));

        (_builder.Get("Skill.Stealth") == 2).Should().Be(ends);
    }

    [Fact]
    public void AModifierWithHoursEndsByTheWorldsClockAndNeverByRealSeconds()
    {
        _builder.WithModifier("Modifier.Test", "\"hours\": 8, \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 1 } ]").Build();
        _builder.Apply("Modifier.Test");

        for (int i = 0; i < 100; i++)
        {
            _builder.Game.Engine.Time.Advance(TimeSpan.FromHours(1));
            _builder.Game.RunFrame();
        }

        float standing = _builder.Get("Skill.Stealth");
        _builder.Game.Clock.Advance(7.9f);
        _builder.Run();
        float before = _builder.Get("Skill.Stealth");
        _builder.Game.Clock.Advance(0.2f);
        _builder.Run();

        standing.Should().Be(3);
        before.Should().Be(3);
        _builder.Get("Skill.Stealth").Should().Be(2);
    }

    [Fact]
    public void AModifierUntilTheSceneIsLeftEndsAsTheGameTravels()
    {
        _builder.WithModifier("Modifier.Test", "\"endsOn\": \"Person.LeftScene\", \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 1 } ]").Build();
        _builder.Apply("Modifier.Test");
        _builder.Apply("Perk.Steady");

        _builder.Game.Scenes.SetTraveller(_builder.Find(AttributesKitTestsBuilder.Fox), true);
        _builder.Game.Scenes.Travel("Cellar.slscene", default);
        _builder.Run(3);

        _builder.Get("Skill.Stealth").Should().Be(2);
        _builder.Sheet.GetLevel(_builder.Modifier("Perk.Steady")).Should().Be(1);
        _builder.Sheet.Entity.Should().Be(_builder.Find(AttributesKitTestsBuilder.Fox));
    }

    [Fact]
    public void APerkIsTakenOnceWhatItRequiresHoldsAndItsPriceCanBePaid()
    {
        _builder.WithModifier("Modifier.Test", "\"lines\": [ { \"attribute\": \"Perk.Points\", \"value\": -1 } ]").Build();
        ModifierDefinition steady = _builder.Modifier("Perk.Steady");
        Sheet sheet = _builder.Sheet;
        _builder.Sheets.Set(sheet, _builder.Attribute("Skill.Perception"), 3);

        bool weak = _builder.Sheets.CanTake(sheet, steady, out LocalizedText needsSkill);
        _builder.Sheets.Set(sheet, _builder.Attribute("Skill.Perception"), 4);
        bool taken = _builder.Sheets.Take(sheet, steady);
        bool again = _builder.Sheets.CanTake(sheet, steady, out LocalizedText needsNothing);
        bool poor = _builder.Sheets.CanTake(sheet, _builder.Modifier("Modifier.Test"), out LocalizedText needsPoints);

        weak.Should().BeFalse();
        needsSkill.Text.Should().Be("Perception");
        taken.Should().BeTrue();
        _builder.Get("Perk.Points").Should().Be(0);
        sheet.GetGrant(_builder.Tag("Ability.Lockpick")).Should().Be(1);
        again.Should().BeFalse();
        needsNothing.Should().Be(AttributeTexts.Taken);
        poor.Should().BeFalse();
        needsPoints.Text.Should().Be("Points");
    }

    [Fact]
    public void APerkTheSheetStartsWithIsNotTakenAgainAndOneWithLevelsGoesOnFromThere()
    {
        _builder.WithModifier("Modifier.Test", "\"levels\": 2, \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 1, \"perLevel\": 1 } ]")
            .WithData("Raven.sldata", "{ \"type\": \"sheet\", \"id\": \"Person.Raven\", \"kept\": true, \"modifiers\": [ \"Modifier.Test\" ] }").Build();
        ModifierDefinition perk = _builder.Modifier("Modifier.Test");
        Sheet raven = _builder.Sheets.Find(_builder.Tag("Person.Raven"))!;
        int on = raven.Modifiers.Length;

        bool taken = _builder.Sheets.Take(raven, perk);
        bool again = _builder.Sheets.CanTake(raven, perk, out LocalizedText needs);

        taken.Should().BeTrue();
        raven.GetLevel(perk).Should().Be(2);
        raven.Modifiers.Length.Should().Be(on, "it is one level more of the one there");
        again.Should().BeFalse();
        needs.Should().Be(AttributeTexts.Taken);
    }

    [Fact]
    public void TheCountedLinesOfABreakdownGiveTheNumberWhateverIsOnTheSheet()
    {
        _builder.WithModifier("Modifier.Test", "\"levels\": 3, \"group\": \"Drink\", \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 1.4, \"perLevel\": 1 }, { \"attribute\": \"Skill.Strength\", \"op\": \"times\", \"value\": 1.5 } ]")
            .WithModifier("Modifier.Other", "\"group\": \"Drink\", \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": -7 }, { \"attribute\": \"Skill.Strength\", \"op\": \"times\", \"value\": 4 }, { \"attribute\": \"Body.Carry\", \"value\": 3.7 } ]")
            .WithModifier("Modifier.Bold", "\"lines\": [ { \"attribute\": \"Skill.Stealth\", \"op\": \"set\", \"value\": 6.2 }, { \"attribute\": \"Body.MostHealth\", \"value\": -60 } ]").Build();
        string[] names = new string[] { "Modifier.Test", "Modifier.Other", "Modifier.Bold", "Perk.Steady" };
        Random random = new Random(7);

        for (int step = 0; step < 200; step++)
        {
            ModifierDefinition modifier = _builder.Modifier(names[random.Next(names.Length)]);
            if (random.Next(2) == 0)
            {
                _builder.Sheets.Remove(_builder.Sheet, modifier, default);
            }
            else
            {
                _builder.Sheets.Apply(_builder.Sheet, modifier, default);
            }

            _builder.Sheets.Change(_builder.Sheet, _builder.Attribute("Body.Intoxication"), random.Next(-40, 40));
            foreach (AttributeDefinition attribute in _builder.Sheets.Attributes)
            {
                Fold(attribute).Should().BeApproximately(_builder.Sheet.Get(attribute), 0.0001f, attribute.Name.Text);
            }
        }
    }

    [Fact]
    public void AChangedNumberIsToldOnceWithWhatItWas()
    {
        _builder.Build();
        long number = _builder.Game.RuleChanges.Number;

        _builder.Sheets.Change(_builder.Sheet, _builder.Attribute("Body.Intoxication"), 30);

        SheetEvent[] events = _builder.Sheets.Events.AsSpan().ToArray();
        SheetEvent perception = events.Single(item => item.Type == SheetEventType.NumberChanged && item.Subject == _builder.Tag("Skill.Perception"));
        perception.Old.Should().Be(4);
        perception.New.Should().Be(2);
        perception.Entity.Should().Be(_builder.Find(AttributesKitTestsBuilder.Fox));
        events.Count(item => item.Type == SheetEventType.Woke).Should().Be(1);
        _builder.Game.RuleChanges.Number.Should().BeGreaterThan(number);
    }

    [Fact]
    public void ASecondEntityNamingAKeptPersonIsToldAndGoesWithout()
    {
        _builder.WithEntries(", { \"id\": \"00000000000000a2\", \"name\": \"Double\", \"transform\": { }, \"attributes\": { \"sheet\": \"Person.Fox\" } }").Build();

        _builder.Sheets.Find(_builder.Find("00000000000000a2")).Should().BeNull();
        _builder.Sheet.Entity.Should().Be(_builder.Find(AttributesKitTestsBuilder.Fox));
        _builder.Told().Should().Contain("Double");
    }

    [Fact]
    public void EachKeptPersonHasNumbersOfHisOwnWithOrWithoutAnEntity()
    {
        _builder.Build();
        Sheet raven = _builder.Sheets.Find(_builder.Tag("Person.Raven"))!;

        _builder.Do("{ \"type\": \"changeAttribute\", \"attribute\": \"Skill.Perception\", \"add\": 1, \"person\": \"Person.Raven\" }");
        _builder.Game.Entities.Destroy(_builder.Find(AttributesKitTestsBuilder.Fox));
        _builder.Run(2);

        raven.Get(_builder.Attribute("Skill.Perception")).Should().Be(9);
        _builder.Get("Skill.Perception").Should().Be(4);
        _builder.Sheet.Entity.IsNone.Should().BeTrue();
    }

    [Fact]
    public void ASheetThatIsNotKeptEndsWithItsEntity()
    {
        _builder.Build();
        int before = _builder.Sheets.All.Count;

        _builder.Game.Entities.Destroy(_builder.Find(AttributesKitTestsBuilder.Door));
        _builder.Run(2);

        _builder.Sheets.All.Count.Should().Be(before - 1);
    }

    [Fact]
    public void PastItsMostModifiersASheetRefusesOneAndTellsIt()
    {
        _builder.WithModifier("Modifier.Test", "\"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 0 } ]").Build();
        ModifierDefinition modifier = _builder.Modifier("Modifier.Test");

        bool applied = true;
        for (int i = 0; i < Sheet.MostModifiers; i++)
        {
            applied = _builder.Sheets.Apply(_builder.Sheet, modifier, new Tag(i + 1));
        }

        applied.Should().BeFalse();
        _builder.Sheet.Modifiers.Length.Should().Be(Sheet.MostModifiers);
        _builder.Told().Should().Contain("is not applied");
    }

    // The number a player would work out from the lines he reads.
    private float Fold(AttributeDefinition attribute)
    {
        List<BreakdownLine> lines = new List<BreakdownLine>();
        _builder.Sheet.Explain(attribute, lines);
        float sum = 0;
        float product = 1;
        float? set = null;
        foreach (BreakdownLine line in lines)
        {
            if (line.State != BreakdownStateType.Counted)
            {
                continue;
            }

            if (line.Op == ModifierOpType.Add)
            {
                sum += line.Value;
            }
            else if (line.Op == ModifierOpType.Times)
            {
                product *= line.Value;
            }
            else
            {
                set = line.Value;
            }
        }

        return set ?? sum * product;
    }
}
