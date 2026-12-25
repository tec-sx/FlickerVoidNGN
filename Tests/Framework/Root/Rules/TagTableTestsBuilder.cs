using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Rules;

public sealed class TagTableTestsBuilder
{
    public TagTableTestsBuilder()
    {
        Tags = new TagRegistry();
        Entities = new EntityManager(16);
    }

    public TagRegistry Tags { get; }

    public EntityManager Entities { get; }

    public TagTable Build()
    {
        return new TagTable(Tags, new RuleChanges());
    }
}
