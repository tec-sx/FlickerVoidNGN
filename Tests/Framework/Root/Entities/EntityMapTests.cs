using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Entities;

public class EntityMapTests
{
    [Fact]
    public void AddsRowsAtTheEnd()
    {
        EntityMap map = new EntityMap();

        int first = map.Add(new Entity(40, 1));
        int second = map.Add(new Entity(3, 1));

        first.Should().Be(0);
        second.Should().Be(1);
        map.Count.Should().Be(2);
        map.GetRow(new Entity(3, 1)).Should().Be(1);
        map.GetEntity(0).Should().Be(new Entity(40, 1));
        map.Entities.ToArray().Should().Equal(new Entity(40, 1), new Entity(3, 1));
    }

    [Fact]
    public void AnEntityWithoutARowHasRowMinusOne()
    {
        EntityMap map = new EntityMap();
        map.Add(new Entity(2, 1));

        map.GetRow(new Entity(7, 1)).Should().Be(-1);
        map.GetRow(new Entity(100000, 1)).Should().Be(-1);
        map.GetRow(Entity.None).Should().Be(-1);
        map.Has(new Entity(7, 1)).Should().BeFalse();
    }

    [Fact]
    public void AnotherLifeOfTheSameIndexHasNoRow()
    {
        EntityMap map = new EntityMap();
        map.Add(new Entity(2, 1));

        map.GetRow(new Entity(2, 2)).Should().Be(-1);
        map.Has(new Entity(2, 1)).Should().BeTrue();
    }

    [Fact]
    public void MovesTheLastRowIntoTheGap()
    {
        EntityMap map = new EntityMap();
        Entity a = new Entity(1, 1);
        Entity b = new Entity(2, 1);
        Entity c = new Entity(3, 1);
        map.Add(a);
        map.Add(b);
        map.Add(c);

        bool removed = map.Remove(a, out int row, out int movedRow);

        removed.Should().BeTrue();
        row.Should().Be(0);
        movedRow.Should().Be(2);
        map.Count.Should().Be(2);
        map.GetRow(c).Should().Be(0);
        map.GetRow(b).Should().Be(1);
        map.Has(a).Should().BeFalse();
    }

    [Fact]
    public void RemovingTheLastRowMovesNothingElse()
    {
        EntityMap map = new EntityMap();
        Entity a = new Entity(1, 1);
        Entity b = new Entity(2, 1);
        map.Add(a);
        map.Add(b);

        map.Remove(b, out int row, out int movedRow);

        row.Should().Be(1);
        movedRow.Should().Be(1);
        map.GetRow(a).Should().Be(0);
    }

    [Fact]
    public void RemovingAnEntityWithoutARowSaysSo()
    {
        EntityMap map = new EntityMap();
        map.Add(new Entity(1, 1));

        bool removed = map.Remove(new Entity(9, 1), out int row, out int movedRow);

        removed.Should().BeFalse();
        row.Should().Be(-1);
        movedRow.Should().Be(-1);
        map.Count.Should().Be(1);
    }

    [Fact]
    public void AddingAnEntityTwiceThrows()
    {
        EntityMap map = new EntityMap();
        map.Add(new Entity(1, 1));

        Action add = () => map.Add(new Entity(1, 1));

        add.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void NoneHasNoRow()
    {
        EntityMap map = new EntityMap();
        map.Add(new Entity(1, 1));

        Action add = () => map.Add(Entity.None);

        add.Should().Throw<ArgumentException>();
        map.GetRow(Entity.None).Should().Be(-1);
        map.Has(Entity.None).Should().BeFalse();
    }

    [Fact]
    public void GrowsPastItsFirstSize()
    {
        EntityMap map = new EntityMap(2);
        for (int i = 0; i < 1000; i++)
        {
            map.Add(new Entity(i * 7, 1));
        }

        map.Count.Should().Be(1000);
        map.GetRow(new Entity(999 * 7, 1)).Should().Be(999);
    }

    [Fact]
    public void ReordersItsRows()
    {
        EntityMap map = new EntityMap();
        Entity a = new Entity(1, 1);
        Entity b = new Entity(2, 1);
        Entity c = new Entity(3, 1);
        map.Add(a);
        map.Add(b);
        map.Add(c);

        // a to row 1, b to row 2, c to row 0
        map.Reorder(new int[] { 1, 2, 0 });

        map.GetRow(c).Should().Be(0);
        map.GetRow(a).Should().Be(1);
        map.GetRow(b).Should().Be(2);
        map.Entities.ToArray().Should().Equal(c, a, b);
    }
}
