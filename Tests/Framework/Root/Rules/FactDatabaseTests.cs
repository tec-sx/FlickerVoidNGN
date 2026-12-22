using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Rules;

public class FactDatabaseTests
{
    [Fact]
    public void AFactNeverSetIsNone()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();
        Tag found = builder.Tags.Declare("Found.CellarKey");

        facts.Get(found).Should().Be(FactValue.None);
        facts.GetBool(found).Should().BeFalse();
        facts.GetInt(found).Should().Be(0);
        facts.Count.Should().Be(0);
    }

    [Fact]
    public void KeepsWhatWasSet()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();
        Tag found = builder.Tags.Declare("Found.CellarKey");
        Tag gold = builder.Tags.Declare("Money.Gold");
        Tag weather = builder.Tags.Declare("World.Weather");
        Tag rain = builder.Tags.Declare("Weather.Rain");

        facts.Set(found, FactValue.From(true));
        facts.Set(gold, FactValue.From(12));
        facts.Set(weather, FactValue.From(rain));

        facts.GetBool(found).Should().BeTrue();
        facts.GetInt(gold).Should().Be(12);
        facts.GetNumber(gold).Should().Be(12f);
        facts.Get(weather).AsTag.Should().Be(rain);
        facts.Count.Should().Be(3);
    }

    [Fact]
    public void AddsToAWholeNumberStartingFromNothing()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();
        Tag experience = builder.Tags.Declare("Experience.Perception");

        facts.Add(experience, FactValue.From(10));
        facts.Add(experience, FactValue.From(5));

        facts.GetInt(experience).Should().Be(15);
        facts.Get(experience).Kind.Should().Be(FactKindType.Int);
    }

    [Fact]
    public void ListsAChangeAfterItsTurnOnlyWhenTheValueDiffers()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();
        Tag found = builder.Tags.Declare("Found.CellarKey");

        facts.Set(found, FactValue.From(true));
        facts.Changes.Length.Should().Be(0);
        facts.Update();
        facts.Set(found, FactValue.From(true));

        facts.Changes.Length.Should().Be(1);
        facts.Changes[0].Fact.Should().Be(found);
        facts.Changes[0].Subject.Should().Be(EntityId.None);
        facts.Changes[0].Before.Should().Be(FactValue.None);
        facts.Changes[0].After.Should().Be(FactValue.From(true));
        facts.Update();
        facts.Changes.Length.Should().Be(0);
    }

    [Fact]
    public void ClearingABranchPutsItsFactsBackToTheirStart()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();
        Tag stage = builder.Tags.Declare("Quest.Cellar.Stage");
        Tag found = builder.Tags.Declare("Quest.Cellar.Found");
        Tag gold = builder.Tags.Declare("Money.Gold");
        facts.Declare(stage, FactValue.From(1));
        facts.Set(stage, FactValue.From(3));
        facts.Set(found, FactValue.From(true));
        facts.Set(gold, FactValue.From(40));

        facts.Clear(builder.Tags.Get("Quest.Cellar"));

        facts.GetInt(stage).Should().Be(1);
        facts.Get(found).Should().Be(FactValue.None);
        facts.GetInt(gold).Should().Be(40);
    }

    [Fact]
    public void DeclaringAgainChangesOnlyTheStart()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();
        Tag stage = builder.Tags.Declare("Quest.Cellar.Stage");
        facts.Declare(stage, FactValue.From(1));
        facts.Set(stage, FactValue.From(2));

        facts.Declare(stage, FactValue.From(5));

        facts.GetInt(stage).Should().Be(2);
        facts.Clear(stage);
        facts.GetInt(stage).Should().Be(5);
    }

    [Fact]
    public void KeepsFactsAboutEachEntityApart()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();
        Tag met = builder.Tags.Declare("Talk.Met");
        EntityId innkeeper = new EntityId(0x10);
        EntityId guard = new EntityId(0x20);

        facts.Set(met, innkeeper, FactValue.From(true));

        facts.Get(met, innkeeper).AsBool.Should().BeTrue();
        facts.Get(met, guard).Should().Be(FactValue.None);
        facts.Get(met).Should().Be(FactValue.None);
        facts.Count.Should().Be(0);
    }

    [Fact]
    public void SettingNoneForgetsAFactAboutAnEntity()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();
        Tag met = builder.Tags.Declare("Talk.Met");
        EntityId innkeeper = new EntityId(0x10);
        facts.Set(met, innkeeper, FactValue.From(true));
        facts.Update();

        facts.Set(met, innkeeper, FactValue.None);
        facts.Update();

        facts.Get(met, innkeeper).Should().Be(FactValue.None);
        facts.Changes.Length.Should().Be(1);
        facts.Changes[0].Subject.Should().Be(innkeeper);
        facts.Changes[0].Before.AsBool.Should().BeTrue();
        facts.Changes[0].After.Should().Be(FactValue.None);
    }

    [Fact]
    public void ClearingABranchForgetsWhatWasKnownAboutEntitiesUnderIt()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();
        Tag met = builder.Tags.Declare("Talk.Met");
        Tag owes = builder.Tags.Declare("Debt.Owes");
        EntityId innkeeper = new EntityId(0x10);
        facts.Set(met, innkeeper, FactValue.From(true));
        facts.Set(owes, innkeeper, FactValue.From(3));
        facts.Update();

        facts.Clear(builder.Tags.Get("Talk"));
        facts.Update();

        facts.Get(met, innkeeper).Should().Be(FactValue.None);
        facts.Get(owes, innkeeper).AsInt.Should().Be(3);
        facts.Changes.Length.Should().Be(1);
        facts.Changes[0].Fact.Should().Be(met);
    }

    [Fact]
    public void GivesItsGameFactsBySlotForSaves()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();
        Tag found = builder.Tags.Declare("Found.CellarKey");
        Tag gold = builder.Tags.Declare("Money.Gold");
        facts.Set(gold, FactValue.From(7));
        facts.Set(found, FactValue.From(true));

        ReadOnlySpan<FactValue> values = facts.Values;

        values.Length.Should().Be(2);
        facts.GetFact(0).Should().Be(gold);
        values[0].AsInt.Should().Be(7);
        facts.GetFact(1).Should().Be(found);
        values[1].AsBool.Should().BeTrue();
    }

    [Fact]
    public void GrowsPastItsFirstTables()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();
        Tag[] tags = new Tag[300];
        for (int i = 0; i < tags.Length; i++)
        {
            tags[i] = builder.Tags.Declare("Counter.C" + i);
        }

        for (int i = 0; i < tags.Length; i++)
        {
            facts.Set(tags[i], FactValue.From(i));
            facts.Set(tags[i], new EntityId(1), FactValue.From(i * 2));
        }

        for (int i = 0; i < tags.Length; i++)
        {
            facts.GetInt(tags[i]).Should().Be(i);
            facts.Get(tags[i], new EntityId(1)).AsInt.Should().Be(i * 2);
        }

        facts.Count.Should().Be(300);
    }

    [Fact]
    public void NoneIsNotAFact()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();

        Action set = () => facts.Set(Tag.None, FactValue.From(1));

        set.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ANumberKeepsItsFractionWhenAddedTo()
    {
        FactDatabaseTestsBuilder builder = new FactDatabaseTestsBuilder();
        FactDatabase facts = builder.Build();
        Tag health = builder.Tags.Declare("Body.Health");
        facts.Set(health, FactValue.From(2.5f));

        facts.Add(health, FactValue.From(1));
        facts.Add(health, FactValue.From(-0.25f));

        facts.GetNumber(health).Should().Be(3.25f);
        facts.Get(health).Kind.Should().Be(FactKindType.Number);
    }

    [Fact]
    public void ANumberThatIsNotFiniteIsNoValueAndMinusZeroIsFalse()
    {
        FactValue.From(float.NaN).Should().Be(FactValue.None);
        FactValue.From(float.PositiveInfinity).Should().Be(FactValue.None);
        FactValue.From(-0.0f).AsBool.Should().BeFalse();
        FactValue.From(0.5f).AsBool.Should().BeTrue();
    }
}
