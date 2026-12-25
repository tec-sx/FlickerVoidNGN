using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Entities;

public sealed class EntityManagerTestsBuilder
{
    private int _capacity = 16;

    public EntityManagerTestsBuilder WithCapacity(int capacity)
    {
        _capacity = capacity;
        return this;
    }

    public EntityManager Build()
    {
        return new EntityManager(_capacity);
    }
}
