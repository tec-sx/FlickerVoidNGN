using System.Text.Json;
using System.Text.Json.Serialization;
using Straylight.Engine.Services.Logging;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Rules;

public class RuleTypesTests
{
    [Fact]
    public void AKindTellsToolsTheFieldsItTakesAsItReadsThem()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();

        RuleForm fact = rules.FindForm("fact")!;
        RuleForm add = rules.FindForm("addFact")!;
        string[] compares;
        bool hasWords = fact.TryGetWords("compare", out compares);

        fact.Defaults.ToJsonString().Should().Be("{\"fact\":\"\",\"compare\":\"equal\",\"value\":true,\"not\":false}");
        fact.NamesTag("fact").Should().BeTrue();
        hasWords.Should().BeTrue();
        compares.Should().Contain("greater");
        add.NamesTag("fact").Should().BeTrue();
        add.Defaults.Should().NotContainKey("not", "only a condition is turned round");
        rules.FindForm("nothing").Should().BeNull();
        rules.ConditionNames.Should().Contain("hasTag");
        rules.EffectNames.Should().Contain("grantTag");
    }

    [Fact]
    public void AskWhetherTheTargetOrTheInstigatorCarriesATag()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        Tag drunk = builder.Tags.Declare("Status.Drunk.Tipsy");
        builder.Tags.Declare("Status.Drunk");
        using JsonDocument onTarget = JsonDocument.Parse("{\"type\":\"hasTag\",\"tag\":\"Status.Drunk\"}");
        using JsonDocument onInstigator = JsonDocument.Parse("{\"type\":\"hasTag\",\"tag\":\"Status.Drunk\",\"on\":\"instigator\"}");
        Condition target = rules.ReadCondition(onTarget.RootElement);
        Condition instigator = rules.ReadCondition(onInstigator.RootElement);

        builder.Carried.Grant(builder.Instigator, drunk);

        target.Evaluate(builder.Context).Should().BeFalse();
        instigator.Evaluate(builder.Context).Should().BeTrue();
    }

    [Fact]
    public void AConditionWrittenWithNotHoldsWhileTheOneWrittenDoesNot()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        Tag drunk = builder.Tags.Declare("Status.Drunk");
        using JsonDocument document = JsonDocument.Parse("{\"type\":\"hasTag\",\"tag\":\"Status.Drunk\",\"not\":true,\"failureText\":{\"key\":\"Sober\",\"text\":\"Be sober\"}}");
        Condition sober = rules.ReadCondition(document.RootElement);

        bool before = sober.Evaluate(builder.Context);
        builder.Carried.Grant(builder.Target, drunk);

        before.Should().BeTrue();
        sober.Evaluate(builder.Context).Should().BeFalse();
        sober.FailureText.Text.Should().Be("Be sober");
    }

    [Theory]
    [InlineData(20, 6, 23, true)]
    [InlineData(20, 6, 5.5f, true)]
    [InlineData(20, 6, 6, false)]
    [InlineData(20, 6, 12, false)]
    [InlineData(8, 17, 8, true)]
    [InlineData(8, 17, 18, false)]
    public void TheHourIsAskedOverMidnightToo(float from, float to, float hour, bool holds)
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        builder.Clock.Set(1, hour);
        using JsonDocument document = JsonDocument.Parse("{\"type\":\"hour\",\"from\":" + from + ",\"to\":" + to + "}");

        Condition condition = rules.ReadCondition(document.RootElement);

        condition.Evaluate(builder.Context).Should().Be(holds);
    }

    [Fact]
    public void AFactIsComparedWithTrueWhenNoValueIsWritten()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        Tag found = builder.Tags.Declare("Found.CellarKey");
        using JsonDocument document = JsonDocument.Parse("{\"type\":\"fact\",\"fact\":\"Found.CellarKey\"}");
        Condition condition = rules.ReadCondition(document.RootElement);

        bool before = condition.Evaluate(builder.Context);
        builder.Facts.Set(found, FactValue.From(true));

        before.Should().BeFalse();
        condition.Evaluate(builder.Context).Should().BeTrue();
    }

    [Theory]
    [InlineData("equal", 3, true)]
    [InlineData("notEqual", 3, false)]
    [InlineData("less", 4, true)]
    [InlineData("lessOrEqual", 3, true)]
    [InlineData("greater", 2, true)]
    [InlineData("greaterOrEqual", 4, false)]
    public void ComparesAFactWithANumber(string compare, int value, bool holds)
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        Tag stage = builder.Tags.Declare("Quest.Cellar.Stage");
        builder.Facts.Set(stage, FactValue.From(3));
        string json = "{\"type\":\"fact\",\"fact\":\"Quest.Cellar.Stage\",\"compare\":\"" + compare + "\",\"value\":" + value + "}";
        using JsonDocument document = JsonDocument.Parse(json);

        Condition condition = rules.ReadCondition(document.RootElement);

        condition.Evaluate(builder.Context).Should().Be(holds);
    }

    [Fact]
    public void ATagValueIsOnlyEqualOrNot()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        Tag weather = builder.Tags.Declare("World.Weather");
        Tag rain = builder.Tags.Declare("Weather.Rain");
        builder.Tags.Declare("Weather.Sun");
        builder.Facts.Set(weather, FactValue.From(rain));
        using JsonDocument isRain = JsonDocument.Parse("{\"type\":\"fact\",\"fact\":\"World.Weather\",\"value\":\"Weather.Rain\"}");
        using JsonDocument notSun = JsonDocument.Parse("{\"type\":\"fact\",\"fact\":\"World.Weather\",\"compare\":\"notEqual\",\"value\":\"Weather.Sun\"}");
        using JsonDocument greater = JsonDocument.Parse("{\"type\":\"fact\",\"fact\":\"World.Weather\",\"compare\":\"greater\",\"value\":\"Weather.Rain\"}");

        rules.ReadCondition(isRain.RootElement).Evaluate(builder.Context).Should().BeTrue();
        rules.ReadCondition(notSun.RootElement).Evaluate(builder.Context).Should().BeTrue();
        rules.ReadCondition(greater.RootElement).Evaluate(builder.Context).Should().BeFalse();
    }

    [Fact]
    public void AppliesEffectsInTheirOrder()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        Tag found = builder.Tags.Declare("Found.CellarKey");
        Tag experience = builder.Tags.Declare("Experience.Perception");
        Tag drunk = builder.Tags.Declare("Status.Drunk");
        Tag sober = builder.Tags.Declare("Status.Sober");
        builder.Carried.Grant(builder.Instigator, sober);
        string json = "[" +
            "{\"type\":\"setFact\",\"fact\":\"Found.CellarKey\"}," +
            "{\"type\":\"addFact\",\"fact\":\"Experience.Perception\",\"amount\":10}," +
            "{\"type\":\"addFact\",\"fact\":\"Experience.Perception\"}," +
            "{\"type\":\"grantTag\",\"tag\":\"Status.Drunk\",\"on\":\"instigator\"}," +
            "{\"type\":\"revokeTag\",\"tag\":\"Status.Sober\",\"on\":\"instigator\"}" +
            "]";
        using JsonDocument document = JsonDocument.Parse(json);
        EffectList effects = rules.ReadEffects(document.RootElement);

        effects.Apply(builder.Context);

        effects.Effects.Length.Should().Be(5);
        builder.Facts.GetBool(found).Should().BeTrue();
        builder.Facts.GetInt(experience).Should().Be(11);
        builder.Carried.Has(builder.Instigator, drunk).Should().BeTrue();
        builder.Carried.Has(builder.Instigator, sober).Should().BeFalse();
        builder.Carried.Has(builder.Target, drunk).Should().BeFalse();
    }

    [Fact]
    public void ConditionsInAnArrayMustAllHold()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        Tag found = builder.Tags.Declare("Found.CellarKey");
        Tag drunk = builder.Tags.Declare("Status.Drunk");
        builder.Facts.Set(found, FactValue.From(true));
        string json = "[{\"type\":\"fact\",\"fact\":\"Found.CellarKey\"},{\"type\":\"hasTag\",\"tag\":\"Status.Drunk\"}]";
        using JsonDocument document = JsonDocument.Parse(json);
        ConditionSet set = rules.ReadConditions(document.RootElement);

        bool before = set.Evaluate(builder.Context);
        builder.Carried.Grant(builder.Target, drunk);

        set.Mode.Should().Be(ConditionModeType.All);
        before.Should().BeFalse();
        set.Evaluate(builder.Context).Should().BeTrue();
    }

    [Fact]
    public void ConditionsInAnyModeNeedOneToHold()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        Tag drunk = builder.Tags.Declare("Status.Drunk");
        builder.Tags.Declare("Found.CellarKey");
        string json = "{\"mode\":\"any\",\"conditions\":[{\"type\":\"fact\",\"fact\":\"Found.CellarKey\"},{\"type\":\"hasTag\",\"tag\":\"Status.Drunk\"}]}";
        using JsonDocument document = JsonDocument.Parse(json);
        ConditionSet set = rules.ReadConditions(document.RootElement);

        bool before = set.Evaluate(builder.Context);
        builder.Carried.Grant(builder.Target, drunk);

        set.Mode.Should().Be(ConditionModeType.Any);
        before.Should().BeFalse();
        set.Evaluate(builder.Context).Should().BeTrue();
    }

    [Fact]
    public void AnEmptySetHolds()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        using JsonDocument document = JsonDocument.Parse("[]");

        ConditionSet set = rules.ReadConditions(document.RootElement);

        set.Evaluate(builder.Context).Should().BeTrue();
        ConditionSet.Empty.Evaluate(builder.Context).Should().BeTrue();
        set.FindFailed(builder.Context).Should().BeNull();
    }

    [Fact]
    public void FindsTheFirstConditionThatFailsWithItsText()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        builder.Tags.Declare("Found.CellarKey");
        builder.Tags.Declare("Status.Drunk");
        string json = "[{\"type\":\"hasTag\",\"tag\":\"Status.Drunk\",\"failureText\":{\"key\":\"Rule.Sober\",\"text\":\"Too sober\"}}," +
            "{\"type\":\"fact\",\"fact\":\"Found.CellarKey\"}]";
        using JsonDocument document = JsonDocument.Parse(json);
        ConditionSet set = rules.ReadConditions(document.RootElement);

        Condition? failed = set.FindFailed(builder.Context);

        failed.Should().BeSameAs(set.Conditions[0]);
        failed!.FailureText.Key.Should().Be("Rule.Sober");
        failed.FailureText.Text.Should().Be("Too sober");
    }

    [Fact]
    public void ARequirementThatIsNoObjectThrows()
    {
        RuleTypes rules = new RuleTypesTestsBuilder().Build();
        using JsonDocument document = JsonDocument.Parse("\"Skill.Lockpick\"");
        JsonElement data = document.RootElement.Clone();

        Action read = () => rules.ReadRequirement(data);

        read.Should().Throw<JsonException>();
    }

    [Fact]
    public void ReadsARequirementWithItsCheckAndWhatItNeeds()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        Tag check = builder.Tags.Declare("Check.Lockpick");
        builder.Tags.Declare("Item.Lockpick");
        string json = "{\"conditions\":[{\"type\":\"hasTag\",\"tag\":\"Item.Lockpick\",\"on\":\"instigator\"}]," +
            "\"check\":\"Check.Lockpick\",\"needs\":{\"key\":\"Needs.Lockpick\",\"text\":\"A lockpick\",\"note\":\"On a locked choice\"}}";
        using JsonDocument document = JsonDocument.Parse(json);

        Requirement requirement = rules.ReadRequirement(document.RootElement);

        requirement.Conditions.Conditions.Length.Should().Be(1);
        requirement.Check.Should().Be(check);
        requirement.Needs.Key.Should().Be("Needs.Lockpick");
        requirement.Needs.Note.Should().Be("On a locked choice");
    }

    [Fact]
    public void AnUnknownKindIsNamedWhenItThrows()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        using JsonDocument document = JsonDocument.Parse("{\"type\":\"isRaining\"}");
        using JsonDocument untyped = JsonDocument.Parse("{\"tag\":\"Status.Drunk\"}");

        Action read = () => rules.ReadCondition(document.RootElement);
        Action readEffect = () => rules.ReadEffect(document.RootElement);
        Action readUntyped = () => rules.ReadCondition(untyped.RootElement);

        read.Should().Throw<JsonException>().WithMessage("*isRaining*");
        readEffect.Should().Throw<JsonException>().WithMessage("*isRaining*");
        readUntyped.Should().Throw<JsonException>();
    }

    [Fact]
    public void AKitAddsItsOwnKindsReadByItsGeneratedCode()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        Tag lockpick = builder.Tags.Declare("Item.Lockpick");
        RuleTypesTestsJson json = new RuleTypesTestsJson(rules.CreateJsonOptions());
        rules.RegisterCondition("carries", json.Carries);
        rules.RegisterEffect("give", json.Give);
        using JsonDocument condition = JsonDocument.Parse("{\"type\":\"carries\",\"item\":\"Item.Lockpick\",\"count\":2,\"failureText\":{\"key\":\"Needs.Two\",\"text\":\"Two picks\"}}");
        using JsonDocument effect = JsonDocument.Parse("{\"type\":\"give\",\"item\":\"Item.Lockpick\",\"count\":2}");

        Condition carries = rules.ReadCondition(condition.RootElement);
        Effect give = rules.ReadEffect(effect.RootElement);
        bool before = carries.Evaluate(builder.Context);
        give.Apply(builder.Context);

        carries.Should().BeOfType<Carries>().Which.Item.Should().Be(lockpick);
        carries.FailureText.Text.Should().Be("Two picks");
        before.Should().BeFalse();
        carries.Evaluate(builder.Context).Should().BeTrue();
    }

    [Fact]
    public void AKindIsDeclaredOnce()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        RuleTypesTestsJson json = new RuleTypesTestsJson(rules.CreateJsonOptions());

        Action condition = () => rules.RegisterCondition("hasTag", json.Carries);
        Action effect = () => rules.RegisterEffect("setFact", json.Give);

        condition.Should().Throw<InvalidOperationException>().WithMessage("*hasTag*");
        effect.Should().Throw<InvalidOperationException>().WithMessage("*setFact*");
    }

    [Fact]
    public void AKitsDataReadsItsRulesAndWritesThemBackAsWritten()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        builder.Tags.Declare("Quest.Started");
        builder.Tags.Declare("Quest.Done");
        RuleTypes rules = builder.Build();
        RuleTypesTestsJson json = new RuleTypesTestsJson(rules.CreateJsonOptions());
        const string text = "{\"when\":[{\"type\":\"fact\",\"fact\":\"Quest.Started\"}],\"then\":[{\"type\":\"setFact\",\"fact\":\"Quest.Done\"}]}";

        Offer offer = JsonSerializer.Deserialize(text, json.Offer)!;
        string written = JsonSerializer.Serialize(offer, json.Offer);

        offer.When.Conditions.Should().ContainSingle().Which.Should().BeOfType<FactIs>();
        offer.Then.Effects.Should().ContainSingle().Which.Should().BeOfType<SetFact>();
        written.Should().Be(text);
    }

    /// <summary>A kit's data holding rules, as an offer of an interactable does.</summary>
    public sealed class Offer
    {
        public ConditionSet When = ConditionSet.Empty;
        public EffectList Then = EffectList.Empty;
    }

    /// <summary>A kit's condition: the instigator has at least so many of an item, kept here as a fact about the item.</summary>
    public sealed class Carries : Condition
    {
        public Tag Item;
        public int Count;

        public override bool Evaluate(in RuleContext context)
        {
            return context.Facts.GetInt(Item) >= Count;
        }
    }

    public sealed class Give : Effect
    {
        public Tag Item;
        public int Count;

        public override void Apply(in RuleContext context)
        {
            context.Facts.Add(Item, FactValue.From(Count));
        }
    }

    [Fact]
    public void EffectsThatApplyEachOtherInARingAreStoppedAndToldOfOnce()
    {
        RuleTypesTestsBuilder builder = new RuleTypesTestsBuilder();
        RuleTypes rules = builder.Build();
        MemoryLogOutput output = new MemoryLogOutput(8, 1024);
        LogOptions options = new LogOptions();
        options.Outputs = new ILogOutput[] { output };
        using Log log = new Log(options);
        rules.Log = log.Category("Rules");
        RingEffect ring = new RingEffect();
        rules.RegisterEffect("ring", data => ring);
        using JsonDocument three = JsonDocument.Parse("""[ { "type": "ring" }, { "type": "ring" }, { "type": "ring" } ]""");
        ring.List = rules.ReadEffects(three.RootElement);

        ring.List.Apply(builder.Context);
        int first = ring.Applied;
        ring.List.Apply(builder.Context);
        log.Flush();

        first.Should().Be(16, "one effect a level, and none more once the ring was found");
        ring.Applied.Should().Be(32, "the next chain starts from the top");
        output.Count.Should().Be(1);
        output.GetText(0).ToString().Should().Contain("'ring'");
    }

    private sealed class RingEffect : Effect
    {
        public EffectList List = EffectList.Empty;
        public int Applied;

        public override void Apply(in RuleContext context)
        {
            Applied++;
            List.Apply(in context);
        }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(RuleTypesTests.Carries))]
[JsonSerializable(typeof(RuleTypesTests.Give))]
[JsonSerializable(typeof(RuleTypesTests.Offer))]
internal sealed partial class RuleTypesTestsJson : JsonSerializerContext
{
}
