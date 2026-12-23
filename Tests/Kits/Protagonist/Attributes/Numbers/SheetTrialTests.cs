using System;
using System.Collections.Generic;
using System.Linq;
using Straylight.Framework.Rules;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Attributes.Tests.Numbers;

public sealed class SheetTrialTests : IDisposable
{
    private readonly AttributesKitTestsBuilder _builder = new AttributesKitTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AModifierShowsTheNumbersItChangesWithoutTouchingTheGames()
    {
        _builder.WithModifier("Modifier.Test", "\"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 3 } ]").Build();

        List<PreviewLine> lines = Preview(_builder.Modifier("Modifier.Test"));

        PreviewLine line = lines.Single();
        line.Before.Should().Be(2);
        line.After.Should().Be(5);
        _builder.Get("Skill.Stealth").Should().Be(2);
    }

    [Fact]
    public void AnEditedModifierIsWorkedOutFromItsFieldsAsTheyAreNow()
    {
        _builder.WithModifier("Modifier.Test", "\"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 3 } ]").Build();
        ModifierDefinition modifier = _builder.Modifier("Modifier.Test");
        modifier.Lines[0].Value = 1;
        modifier.Lines[0].Attribute = new DefinitionRef<AttributeDefinition>(_builder.Tag("Skill.Perception"));

        List<PreviewLine> lines = Preview(modifier);

        PreviewLine line = lines.Single();
        line.Name.Should().Be(_builder.Attribute("Skill.Perception").Name.Text);
        line.After.Should().Be(line.Before + 1);
    }

    [Fact]
    public void ACheckShowsTheChanceWithoutItsBonusesAndWithThem()
    {
        _builder.WithCheck("Check.Other", "\"attribute\": \"Skill.Stealth\", \"dice\": 1, \"sides\": 10, \"difficulty\": 8, \"bonuses\": [ { \"value\": 2 } ]").Build();

        List<PreviewLine> lines = Preview(_builder.Check("Check.Other"));

        PreviewLine line = lines.Single();
        line.Before.Should().BeApproximately(0.5f, 0.001f);
        line.After.Should().BeApproximately(0.7f, 0.001f);
    }

    [Fact]
    public void APersonsOwnSheetIsTriedWithWhatIsOnItNow()
    {
        _builder.WithModifier("Modifier.Test", "\"lines\": [ { \"attribute\": \"Skill.Stealth\", \"value\": 3 } ]")
            .WithModifier("Modifier.Other", "\"lines\": [ { \"attribute\": \"Skill.Stealth\", \"op\": \"times\", \"value\": 2 } ]").Build();
        _builder.Apply("Modifier.Other");
        AttributeDefinition stealth = _builder.Attribute("Skill.Stealth");
        int on = _builder.Sheet.Modifiers.Length;

        SheetTrial trial = new SheetTrial(_builder.Sheet, _builder.Sheets.Attributes);
        float now = trial.Get(stealth);
        trial.Put(_builder.Modifier("Modifier.Test"));
        trial.WorkOut();

        now.Should().Be(4);
        trial.Get(stealth).Should().Be(10);
        _builder.Get("Skill.Stealth").Should().Be(4);
        _builder.Sheet.Modifiers.Length.Should().Be(on);
    }

    private List<PreviewLine> Preview(Definition definition)
    {
        SheetDefinition person = _builder.Sheet.Definition!;
        List<PreviewLine> lines = new List<PreviewLine>();
        definition.Preview(_builder.Game.Definitions, person, lines);
        return lines;
    }
}
