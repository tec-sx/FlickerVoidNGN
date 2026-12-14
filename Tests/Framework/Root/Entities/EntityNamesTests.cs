using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Entities;

public class EntityNamesTests
{
    [Fact]
    public void FindsAnEntityByItsFileId()
    {
        EntityNames names = new EntityNames();
        Entity entity = new Entity(3, 1);
        EntityId id = new EntityId(0xabc);

        names.Set(entity, id, "Cellar door");

        names.Find(id).Should().Be(entity);
        names.GetId(entity).Should().Be(id);
        names.GetName(entity).Should().Be("Cellar door");
    }

    [Fact]
    public void AnUnknownIdFindsNone()
    {
        EntityNames names = new EntityNames();

        names.Find(new EntityId(5)).Should().Be(Entity.None);
        names.GetId(new Entity(1, 1)).Should().Be(EntityId.None);
        names.GetName(new Entity(1, 1)).Should().BeEmpty();
    }

    [Fact]
    public void AnEntityWithoutANameShowsAnEmptyName()
    {
        EntityNames names = new EntityNames();
        Entity entity = new Entity(3, 1);

        names.Set(entity, new EntityId(1), null);

        names.GetName(entity).Should().BeEmpty();
    }

    [Fact]
    public void SettingAgainChangesBothNames()
    {
        EntityNames names = new EntityNames();
        Entity entity = new Entity(3, 1);
        names.Set(entity, new EntityId(1), "Old");

        names.Set(entity, new EntityId(2), "New");

        names.Find(new EntityId(1)).Should().Be(Entity.None);
        names.Find(new EntityId(2)).Should().Be(entity);
        names.GetName(entity).Should().Be("New");
    }

    [Fact]
    public void AnIdNamesOneEntity()
    {
        EntityNames names = new EntityNames();
        names.Set(new Entity(1, 1), new EntityId(9), "First");

        Action twice = () => names.Set(new Entity(2, 1), new EntityId(9), "Second");

        twice.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void RemovingForgetsBoth()
    {
        EntityNames names = new EntityNames();
        Entity a = new Entity(1, 1);
        Entity b = new Entity(2, 1);
        names.Set(a, new EntityId(10), "A");
        names.Set(b, new EntityId(20), "B");

        names.Remove(a);

        names.Find(new EntityId(10)).Should().Be(Entity.None);
        names.GetId(a).Should().Be(EntityId.None);
        names.Find(new EntityId(20)).Should().Be(b);
        names.GetName(b).Should().Be("B");
    }

    [Fact]
    public void RemovesTheDestroyedInOnePass()
    {
        EntityNames names = new EntityNames();
        Entity a = new Entity(1, 1);
        Entity b = new Entity(2, 1);
        names.Set(a, new EntityId(10), "A");
        names.Set(b, new EntityId(20), "B");

        names.RemoveDestroyed(new Entity[] { a, new Entity(5, 1) });

        names.Count.Should().Be(1);
        names.Find(new EntityId(20)).Should().Be(b);
    }
}
