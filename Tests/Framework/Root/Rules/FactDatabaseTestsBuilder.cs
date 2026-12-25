using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Rules;

public sealed class FactDatabaseTestsBuilder
{
    public FactDatabaseTestsBuilder()
    {
        Tags = new TagRegistry();
    }

    public TagRegistry Tags { get; }

    public FactDatabase Build()
    {
        return new FactDatabase(Tags, new RuleChanges());
    }
}
