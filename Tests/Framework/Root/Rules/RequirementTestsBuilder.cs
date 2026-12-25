using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Tests.Rules;

/// <summary>A requirement that wants a fact and perhaps names a check, a roller that answers as told, and the context to try it in.</summary>
public sealed class RequirementTestsBuilder
{
    private readonly TagRegistry _tags = new TagRegistry();
    private readonly EntityManager _entities = new EntityManager(4);
    private readonly Requirement _requirement = new Requirement();

    public RequirementTestsBuilder()
    {
        Fact = _tags.Declare("Door.Found");
        Facts = new FactDatabase(_tags, new RuleChanges());
        FactIs condition = new FactIs();
        condition.Fact = Fact;
        condition.Value = FactValue.From(true);
        ConditionSet conditions = new ConditionSet();
        conditions.Conditions = new Condition[] { condition };
        _requirement.Conditions = conditions;
        _requirement.Needs = new LocalizedText("Needs", "A door", null);
        Facts.Set(Fact, FactValue.From(true));
        Roller.CanTry(Arg.Any<Tag>(), Arg.Any<RuleContext>()).Returns(true);
    }

    public Tag Fact { get; }

    public FactDatabase Facts { get; }

    public CheckRoller Roller { get; } = Substitute.For<CheckRoller>();

    public RuleContext Context
    {
        get
        {
            return new RuleContext(Entity.None, Entity.None, Facts, new TagTable(_tags, new RuleChanges()), _entities);
        }
    }

    public RequirementTestsBuilder WithCheck()
    {
        _requirement.Check = _tags.Declare("Check.Lockpick");
        return this;
    }

    public Requirement Build()
    {
        return _requirement;
    }
}
