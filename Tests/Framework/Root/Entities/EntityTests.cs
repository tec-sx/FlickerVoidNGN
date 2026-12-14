using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Entities;

public class EntityTests
{
    [Fact]
    public void ZeroIsNone()
    {
        Entity none = default;

        none.IsNone.Should().BeTrue();
        none.Should().Be(Entity.None);
    }

    [Fact]
    public void KeepsItsIndexAndGenerationInFourBytes()
    {
        Entity entity = new Entity(0x123456, 7);

        entity.Index.Should().Be(0x123456);
        entity.Generation.Should().Be(7);
        entity.Value.Should().Be(0x07123456u);
        entity.IsNone.Should().BeFalse();
        System.Runtime.CompilerServices.Unsafe.SizeOf<Entity>().Should().Be(4);
    }

    [Fact]
    public void EntityZeroOfTheFirstGenerationIsNotNone()
    {
        Entity first = new Entity(0, 1);

        first.IsNone.Should().BeFalse();
        first.Should().NotBe(Entity.None);
    }

    [Fact]
    public void TwoLivesOfOneIndexDiffer()
    {
        Entity first = new Entity(5, 1);
        Entity second = new Entity(5, 2);

        (first == second).Should().BeFalse();
        (first != second).Should().BeTrue();
        first.Equals(new Entity(5, 1)).Should().BeTrue();
    }
}
