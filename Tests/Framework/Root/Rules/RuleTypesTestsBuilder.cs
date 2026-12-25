using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Rules;

public sealed class RuleTypesTestsBuilder
{
    public RuleTypesTestsBuilder()
    {
        Tags = new TagRegistry();
        Entities = new EntityManager(16);
        Facts = new FactDatabase(Tags, new RuleChanges());
        Carried = new TagTable(Tags, new RuleChanges());
        Instigator = Entities.Create();
        Target = Entities.Create();
    }

    public TagRegistry Tags { get; }

    public EntityManager Entities { get; }

    public FactDatabase Facts { get; }

    public TagTable Carried { get; }

    public Entity Instigator { get; }

    public Entity Target { get; }

    public WorldClock Clock { get; } = new WorldClock();

    public RuleContext Context
    {
        get
        {
            return new RuleContext(Instigator, Target, Facts, Carried, Entities);
        }
    }

    public RuleTypes Build()
    {
        return new RuleTypes(Tags, Clock);
    }
}
