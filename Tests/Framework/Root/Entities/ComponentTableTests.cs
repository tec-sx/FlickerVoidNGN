using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Entities;

public class ComponentTableTests
{
    [Fact]
    public void GivesTheNewRowToFillIn()
    {
        ComponentTable<Door> table = new ComponentTable<Door>();
        Entity entity = new Entity(4, 1);

        ref Door door = ref table.Add(entity);
        door.Angle = 90;

        table.Get(entity).Angle.Should().Be(90);
        table.Has(entity).Should().BeTrue();
        table.Count.Should().Be(1);
    }

    [Fact]
    public void ANewRowStartsEmptyEvenWhereARowWasRemoved()
    {
        ComponentTable<Door> table = new ComponentTable<Door>();
        Entity first = new Entity(1, 1);
        table.Add(first).Angle = 45;
        table.Remove(first);

        Door again = table.Add(new Entity(2, 1));

        again.Angle.Should().Be(0);
    }

    [Fact]
    public void KeepsItsRowsPackedAfterARemoval()
    {
        ComponentTable<Door> table = new ComponentTable<Door>();
        Entity a = new Entity(1, 1);
        Entity b = new Entity(2, 1);
        Entity c = new Entity(3, 1);
        table.Add(a).Angle = 1;
        table.Add(b).Angle = 2;
        table.Add(c).Angle = 3;

        bool removed = table.Remove(a);

        removed.Should().BeTrue();
        table.Count.Should().Be(2);
        table.Rows.Length.Should().Be(2);
        table.Rows[0].Angle.Should().Be(3);
        table.Rows[1].Angle.Should().Be(2);
        table.Entities.ToArray().Should().Equal(c, b);
        table.Get(c).Angle.Should().Be(3);
    }

    [Fact]
    public void FindsARowOnlyForAnEntityThatHasOne()
    {
        ComponentTable<Door> table = new ComponentTable<Door>();
        Entity entity = new Entity(3, 1);
        table.Add(entity);

        table.TryGetRow(entity, out int row).Should().BeTrue();
        row.Should().Be(0);
        table.TryGetRow(new Entity(3, 2), out int none).Should().BeFalse();
        none.Should().Be(-1);
        table.Remove(new Entity(8, 1)).Should().BeFalse();
    }

    [Fact]
    public void GettingAMissingRowThrows()
    {
        ComponentTable<Door> table = new ComponentTable<Door>();

        Action get = () => table.Get(new Entity(1, 1));

        get.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void GrowsPastItsFirstSize()
    {
        ComponentTable<Door> table = new ComponentTable<Door>(1);
        for (int i = 0; i < 500; i++)
        {
            table.Add(new Entity(i, 1)).Angle = i;
        }

        table.Get(new Entity(499, 1)).Angle.Should().Be(499);
    }

    public struct Door
    {
        public float Angle;
    }
}
