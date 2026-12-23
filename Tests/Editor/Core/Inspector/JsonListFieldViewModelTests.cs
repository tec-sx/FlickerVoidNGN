using System.Linq;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

public sealed class JsonListFieldViewModelTests
{
    private readonly JsonListFieldViewModelTestsBuilder _builder = new JsonListFieldViewModelTestsBuilder();

    [Fact]
    public void ADefinitionsConditionsShowEveryFieldTheirKindTakesAndWriteNoneUntilChanged()
    {
        string before = _builder.Write();

        JsonListFieldViewModel when = _builder.Field<JsonListFieldViewModel>("When");
        RuleFieldViewModel first = (RuleFieldViewModel)when.Items[0];

        when.Items.Select(item => item.Label).Should().Equal("Has Tag", "Hour");
        first.Fields.Select(field => field.Label).Should().Equal("Tag", "On", "Not");
        first.Fields[0].Should().BeOfType<AssetFieldViewModel>().Which.Picker.Current.Should().Be("Guest");
        first.Fields[1].Should().BeOfType<ChoiceFieldViewModel>().Which.Value.Should().Be("instigator");
        _builder.Write().Should().Be(before);
        _builder.Edits.Should().Be(0);
    }

    [Fact]
    public void AValueOfAConditionIsWrittenIntoTheDefinition()
    {
        RuleFieldViewModel hour = (RuleFieldViewModel)_builder.Field<JsonListFieldViewModel>("When").Items[1];

        ((NumberFieldViewModel)hour.Fields[0]).Value = 9;

        _builder.Write().Should().Contain("\"from\":9");
        _builder.Offer.When.Conditions.Should().HaveCount(2);
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void ConditionsAreMovedTakenAwayAndMadeOfAnotherKindWithTheFieldsTheTwoShare()
    {
        JsonListFieldViewModel when = _builder.Field<JsonListFieldViewModel>("When");

        ((RuleFieldViewModel)when.Items[0]).MoveDown();
        string[] moved = when.Items.Select(item => item.Label).ToArray();
        ((RuleFieldViewModel)when.Items[0]).Remove();
        ((RuleFieldViewModel)when.Items[0]).Kind = "Fact";

        moved.Should().Equal("Hour", "Has Tag");
        when.Items.Should().ContainSingle().Which.Label.Should().Be("Fact");
        _builder.Write().Should().Contain("\"when\":[{\"type\":\"fact\"}]");
    }

    [Fact]
    public void AnEmptyListTakesTheKindsItsNameSaysAndAnyIsEnoughIsWrittenOnlyWhenChosen()
    {
        JsonListFieldViewModel then = _builder.Field<JsonListFieldViewModel>("Then");
        JsonListFieldViewModel when = _builder.Field<JsonListFieldViewModel>("When");

        then.AddKind("grantTag");
        ((AssetFieldViewModel)((RuleFieldViewModel)then.Items[0]).Fields[0]).Picker.Choose("Guest.Welcome");
        when.Mode!.Value = "any";

        then.Kinds.Should().Contain("Grant Tag").And.NotContain("Has Tag");
        when.ShowsMode.Should().BeTrue();
        _builder.Write().Should().Contain("\"then\":[{\"type\":\"grantTag\",\"tag\":\"Guest.Welcome\"}]");
        _builder.Write().Should().Contain("\"when\":{\"mode\":\"any\",\"conditions\":[");
    }

    [Fact]
    public void ARequirementsConditionsAndCheckAreEditedTheSameWay()
    {
        RequirementFieldViewModel requires = _builder.Field<RequirementFieldViewModel>("Requires");
        JsonListFieldViewModel conditions = (JsonListFieldViewModel)requires.Fields[0];

        ((RuleFieldViewModel)conditions.Items[0]).Remove();
        conditions.AddKind("hour");
        ((AssetFieldViewModel)requires.Fields[1]).Picker.Choose("Guest");

        _builder.Write().Should().Contain("\"requires\":{\"conditions\":[{\"type\":\"hour\"}],\"check\":\"Guest\"}");
        _builder.Offer.Requires.Check.IsNone.Should().BeFalse();
    }
}
