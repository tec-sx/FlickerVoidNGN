using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Tests.Rules;

public class RequirementTests
{
    private readonly RequirementTestsBuilder _builder = new RequirementTestsBuilder();

    [Fact]
    public void WithNoCheckItPassesOnceItsConditionsHold()
    {
        Requirement requirement = _builder.Build();

        LocalizedText needs;
        requirement.CanTry(_builder.Context, _builder.Roller, out needs).Should().BeTrue();
        requirement.Try(_builder.Context, _builder.Roller).Should().Be(RequirementOutcomeType.Passed);
    }

    [Fact]
    public void WhoseConditionsFailIsRefusedAndTheRollerIsNotAsked()
    {
        Requirement requirement = _builder.WithCheck().Build();
        _builder.Facts.Set(_builder.Fact, FactValue.From(false));

        LocalizedText needs;
        bool can = requirement.CanTry(_builder.Context, _builder.Roller, out needs);
        RequirementOutcomeType outcome = requirement.Try(_builder.Context, _builder.Roller);

        can.Should().BeFalse();
        needs.Text.Should().Be("A door");
        outcome.Should().Be(RequirementOutcomeType.Refused);
        _builder.Roller.DidNotReceive().Roll(Arg.Any<Tag>(), Arg.Any<RuleContext>());
    }

    [Theory]
    [InlineData(true, RequirementOutcomeType.Passed)]
    [InlineData(false, RequirementOutcomeType.Failed)]
    public void WithACheckItEndsAsTheRollerSays(bool rolled, RequirementOutcomeType outcome)
    {
        Requirement requirement = _builder.WithCheck().Build();
        _builder.Roller.Roll(requirement.Check, Arg.Any<RuleContext>()).Returns(rolled);

        requirement.Try(_builder.Context, _builder.Roller).Should().Be(outcome);
    }

    [Fact]
    public void AShutCheckRefusesIt()
    {
        Requirement requirement = _builder.WithCheck().Build();
        _builder.Roller.CanTry(requirement.Check, Arg.Any<RuleContext>()).Returns(false);

        requirement.Try(_builder.Context, _builder.Roller).Should().Be(RequirementOutcomeType.Refused);
    }

    [Fact]
    public void WithACheckAndNothingThatRollsItPasses()
    {
        Requirement requirement = _builder.WithCheck().Build();

        requirement.Try(_builder.Context, null).Should().Be(RequirementOutcomeType.Passed);
    }
}
