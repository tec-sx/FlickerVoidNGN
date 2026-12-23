using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Attributes.Tests;

public sealed class AttributesKitTests : IDisposable
{
    private readonly AttributesKitTestsBuilder _builder = new AttributesKitTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData("{ \"type\": \"attribute\", \"attribute\": \"Skill.Perception\", \"value\": 4 }", true)]
    [InlineData("{ \"type\": \"attribute\", \"attribute\": \"Skill.Perception\", \"value\": 5 }", false)]
    [InlineData("{ \"type\": \"attribute\", \"attribute\": \"Skill.Perception\", \"value\": 5, \"person\": \"Person.Raven\" }", true)]
    [InlineData("{ \"type\": \"attribute\", \"attribute\": \"Lock.Difficulty\", \"compare\": \"equal\", \"value\": 5, \"on\": \"target\" }", true)]
    [InlineData("{ \"type\": \"hasModifier\", \"modifier\": \"Modifier.Bold\" }", true)]
    [InlineData("{ \"type\": \"hasModifier\", \"modifier\": \"Modifier.Bold\", \"level\": 2 }", false)]
    [InlineData("{ \"type\": \"attribute\", \"attribute\": \"Skill.Stealth\", \"value\": 3 }", true)]
    [InlineData("{ \"type\": \"attribute\", \"attribute\": \"Skill.Stealth\", \"value\": 3, \"base\": true }", false)]
    [InlineData("{ \"type\": \"canTake\", \"modifier\": \"Perk.Steady\" }", true)]
    [InlineData("{ \"type\": \"canTake\", \"modifier\": \"Modifier.Bold\" }", true)]
    [InlineData("{ \"type\": \"check\", \"check\": \"Check.Lock\" }", false)]
    [InlineData("{ \"type\": \"checkIs\", \"check\": \"Check.Lock\", \"state\": \"untried\" }", true)]
    [InlineData("{ \"type\": \"checkIs\", \"check\": \"Check.Lock\", \"state\": \"passed\" }", false)]
    public void RulesAskTheSheets(string condition, bool holds)
    {
        WithBold().WithCheck("Check.Lock", "\"attribute\": \"Skill.Perception\", \"difficulty\": 7").Build();
        _builder.Apply("Modifier.Bold");

        _builder.Ask(condition).Should().Be(holds);
    }

    [Fact]
    public void RulesChangeTheSheets()
    {
        WithBold().Build();
        ModifierDefinition bold = _builder.Modifier("Modifier.Bold");

        _builder.Do("{ \"type\": \"changeAttribute\", \"attribute\": \"Skill.Perception\", \"add\": 2 }");
        _builder.Do("{ \"type\": \"setAttribute\", \"attribute\": \"Lock.Difficulty\", \"value\": 9, \"on\": \"target\" }");
        _builder.Do("{ \"type\": \"applyModifier\", \"modifier\": \"Modifier.Bold\", \"source\": \"Item.Ring\", \"level\": 2 }");
        int level = _builder.Sheet.GetLevel(bold);
        _builder.Do("{ \"type\": \"removeModifier\", \"source\": \"Item.Ring\" }");

        _builder.Get("Skill.Perception").Should().Be(6);
        _builder.Sheets.Find(_builder.Find(AttributesKitTestsBuilder.Door))!.Get(_builder.Attribute("Lock.Difficulty")).Should().Be(9);
        level.Should().Be(2);
        _builder.Sheet.GetLevel(bold).Should().Be(0);
    }

    [Fact]
    public void AToldEventEndsWhatLastsUntilIt()
    {
        _builder.WithModifier("Modifier.Test", "\"endsOn\": \"Person.Rested\", \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 1 } ]").Build();
        _builder.Apply("Modifier.Test");

        _builder.Do("{ \"type\": \"tellPerson\", \"event\": \"Person.Rested\" }");

        _builder.Get("Skill.Stealth").Should().Be(2);
    }

    [Theory]
    [InlineData(1, "Lock.Picked", "passed")]
    [InlineData(90, "Lock.Jammed", "failed")]
    public void ARolledCheckAppliesWhatItsOutcomeSays(int difficulty, string fact, string state)
    {
        _builder.WithCheck("Check.Lock", "\"attribute\": \"Skill.Perception\", \"difficulty\": " + difficulty).Build();

        _builder.Do("{ \"type\": \"rollCheck\", \"check\": \"Check.Lock\", \"passed\": [ { \"type\": \"setFact\", \"fact\": \"Lock.Picked\" } ], \"failed\": [ { \"type\": \"setFact\", \"fact\": \"Lock.Jammed\" } ] }");

        _builder.Game.Facts.GetBool(_builder.Tag(fact)).Should().BeTrue();
        _builder.Ask("{ \"type\": \"checkIs\", \"check\": \"Check.Lock\", \"state\": \"" + state + "\" }").Should().BeTrue();
        _builder.Do("{ \"type\": \"forgetCheck\", \"check\": \"Check.Lock\" }");
        _builder.Ask("{ \"type\": \"checkIs\", \"check\": \"Check.Lock\", \"state\": \"untried\" }").Should().BeTrue();
    }

    [Fact]
    public void ASaveKeepsEveryNumberAndWhatEachModifierHasLeft()
    {
        WithBold().WithModifier("Modifier.Test", "\"uses\": 3, \"hours\": 8, \"lines\": [ { \"attribute\": \"Skill.Perception\", \"value\": 1 } ]").WithCheck("Check.Lock", "\"attribute\": \"Skill.Perception\", \"again\": \"always\"").Build();
        Entity fox = _builder.Find(AttributesKitTestsBuilder.Fox);
        _builder.Sheets.Change(_builder.Sheet, _builder.Attribute("Body.Intoxication"), 40);
        _builder.Apply("Modifier.Bold", "Item.Ring", 2);
        _builder.Apply("Modifier.Test");
        _builder.Roll("Check.Lock");
        _builder.Do("{ \"type\": \"changeAttribute\", \"attribute\": \"Skill.Stealth\", \"add\": 3, \"person\": \"Person.Raven\" }");
        _builder.Do("{ \"type\": \"changeAttribute\", \"attribute\": \"Lock.Difficulty\", \"add\": 3, \"on\": \"target\" }");
        _builder.Game.Clock.Advance(2);
        float[] fresh = Values(_builder.Sheet);
        AppliedModifier[] applied = _builder.Sheet.Modifiers.ToArray();
        _builder.Save();

        _builder.Sheets.Remove(_builder.Sheet, null, default);
        _builder.Sheets.Set(_builder.Sheet, _builder.Attribute("Body.Intoxication"), 0);
        _builder.Do("{ \"type\": \"setAttribute\", \"attribute\": \"Skill.Stealth\", \"value\": 0, \"person\": \"Person.Raven\" }");
        _builder.Load();

        Values(_builder.Sheet).Should().Equal(fresh);
        _builder.Sheet.Modifiers.ToArray().Should().Equal(applied);
        _builder.Ask("{ \"type\": \"attribute\", \"attribute\": \"Skill.Stealth\", \"compare\": \"equal\", \"value\": 3, \"person\": \"Person.Raven\" }").Should().BeTrue();
        _builder.Ask("{ \"type\": \"attribute\", \"attribute\": \"Lock.Difficulty\", \"compare\": \"equal\", \"value\": 8, \"on\": \"target\" }").Should().BeTrue();
        fox = _builder.Find(AttributesKitTestsBuilder.Fox);
        _builder.Game.EntityTags.Revoke(fox, _builder.Tag("Status.Drunk"));
        _builder.Sheets.Set(_builder.Sheet, _builder.Attribute("Body.Intoxication"), 0);
        _builder.Game.EntityTags.Has(fox, _builder.Tag("Status.Drunk")).Should().BeFalse("a tag is held once after a load");
    }

    [Fact]
    public void WhatALoadBringsBackEndsAtItsOwnHourAndNotBecauseOfTheLoad()
    {
        _builder.WithModifier("Modifier.Test", "\"hours\": 8, \"endsOn\": \"Person.LeftScene\", \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 1 } ]").Build();
        _builder.Apply("Modifier.Test");
        _builder.Save();
        _builder.Game.Clock.Advance(9);
        _builder.Run();
        float ended = _builder.Get("Skill.Stealth");

        _builder.Load();
        _builder.Run(5);
        float loaded = _builder.Get("Skill.Stealth");
        _builder.Game.Clock.Advance(7.5f);
        _builder.Run();
        float before = _builder.Get("Skill.Stealth");
        _builder.Game.Clock.Advance(1);
        _builder.Run();

        ended.Should().Be(2);
        loaded.Should().Be(3);
        before.Should().Be(3);
        _builder.Get("Skill.Stealth").Should().Be(2);
    }

    [Fact]
    public void ANewGameStartsEverySheetAnew()
    {
        _builder.WithCheck("Check.Lock", "\"attribute\": \"Skill.Perception\", \"difficulty\": 90").Build();
        _builder.Roll("Check.Lock");
        _builder.Apply("Perk.Steady");
        _builder.Do("{ \"type\": \"changeAttribute\", \"attribute\": \"Skill.Stealth\", \"add\": 3, \"person\": \"Person.Raven\" }");

        _builder.Game.Saves.Reset();
        _builder.Game.Scenes.Travel("Start.slscene", default);
        _builder.Run(3);

        _builder.Sheet.GetLevel(_builder.Modifier("Perk.Steady")).Should().Be(0);
        _builder.Ask("{ \"type\": \"attribute\", \"attribute\": \"Skill.Stealth\", \"compare\": \"equal\", \"value\": 0, \"person\": \"Person.Raven\" }").Should().BeTrue();
        _builder.Ask("{ \"type\": \"checkIs\", \"check\": \"Check.Lock\", \"state\": \"untried\" }").Should().BeTrue();
    }

    [Fact]
    public void ASaveNamingWhatTheDataNoLongerHasLosesThatAloneAndTellsIt()
    {
        WithBold().Build();
        _builder.Apply("Modifier.Bold");
        _builder.Apply("Perk.Steady");
        _builder.Sheets.Change(_builder.Sheet, _builder.Attribute("Skill.Stealth"), 4);
        _builder.Save();
        using AttributesKitTestsBuilder later = new AttributesKitTestsBuilder();
        later.WithSaves(_builder.SavesFolder).Build();

        later.Load();

        later.Get("Skill.Stealth").Should().Be(6);
        later.Sheet.GetLevel(later.Modifier("Perk.Steady")).Should().Be(1);
        later.Told().Should().Contain("no longer has");
    }

    [Theory]
    [InlineData("Skill.Stealth", "attribute", "\"least\": 5, \"most\": 1", "most")]
    [InlineData("Modifier.Test", "modifier", "\"lines\": [ { \"value\": 1 } ]", "names no attribute")]
    [InlineData("Modifier.Test", "modifier", "\"levels\": 900, \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 1 } ]", "levels")]
    [InlineData("Check.Lock", "check", "\"attribute\": \"Skill.Stealth\", \"dice\": 50", "dice")]
    [InlineData("Person.Guard", "sheet", "\"values\": [ { \"attribute\": \"Body.Carry\", \"value\": 5 } ]", "worked out from others")]
    public void AWrongFileIsToldAndTheGameGoesOn(string id, string kind, string fields, string told)
    {
        _builder.WithData(id + ".sldata", "{ \"type\": \"" + kind + "\", \"id\": \"" + id + "\", " + fields + " }").Build();

        _builder.Run(2);

        _builder.Told().Should().Contain(id).And.Contain(told);
    }

    [Fact]
    public void AFrameAndAChangeOfANumberAllocateNothing()
    {
        WithBold().Build();
        Sheet sheet = _builder.Sheet;
        AttributeDefinition drink = _builder.Attribute("Body.Intoxication");
        ModifierDefinition bold = _builder.Modifier("Modifier.Bold");
        Tag ring = _builder.Tag("Item.Ring");
        _builder.Run(20);

        long allocated = Allocations.Least(() =>
        {
            _builder.Sheets.Change(sheet, drink, 30);
            _builder.Sheets.Apply(sheet, bold, ring);
            _builder.Run();
            _builder.Sheets.Remove(sheet, bold, ring);
            _builder.Sheets.Change(sheet, drink, -30);
            _builder.Run();
        });

        allocated.Should().Be(0);
    }

    private AttributesKitTestsBuilder WithBold()
    {
        return _builder.WithModifier("Modifier.Bold", "\"levels\": 2, \"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 1 } ]");
    }

    private static float[] Values(Sheet sheet)
    {
        return sheet.Values.ToArray();
    }
}
