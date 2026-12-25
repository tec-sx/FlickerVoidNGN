using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Entities;

public class EntityNamesTests
{
    [Fact]
    public void FindsAnEntityByItsFileId()
    {
        EntityManager entities = new EntityManager();
        EntityNames names = new EntityNames(entities);
        Entity entity = entities.Create();
        EntityId id = new EntityId(0xabc);

        names.Set(entity, id, "Cellar door");

        names.Find(id).Should().Be(entity);
        names.GetId(entity).Should().Be(id);
        names.GetName(entity).Should().Be("Cellar door");
    }

    [Fact]
    public void AnUnknownIdFindsNone()
    {
        EntityManager entities = new EntityManager();
        EntityNames names = new EntityNames(entities);

        names.Find(new EntityId(5)).Should().Be(Entity.None);
        names.GetId(new Entity(1, 1)).Should().Be(EntityId.None);
        names.GetName(new Entity(1, 1)).Should().BeEmpty();
    }

    [Fact]
    public void AnEntityWithoutANameShowsAnEmptyName()
    {
        EntityManager entities = new EntityManager();
        EntityNames names = new EntityNames(entities);
        Entity entity = entities.Create();

        names.Set(entity, new EntityId(1), null);

        names.GetName(entity).Should().BeEmpty();
    }

    [Fact]
    public void SettingAgainChangesBothNames()
    {
        EntityManager entities = new EntityManager();
        EntityNames names = new EntityNames(entities);
        Entity entity = entities.Create();
        names.Set(entity, new EntityId(1), "Old");

        names.Set(entity, new EntityId(2), "New");

        names.Find(new EntityId(1)).Should().Be(Entity.None);
        names.Find(new EntityId(2)).Should().Be(entity);
        names.GetName(entity).Should().Be("New");
    }

    [Fact]
    public void AnIdNamesOneEntity()
    {
        EntityManager entities = new EntityManager();
        EntityNames names = new EntityNames(entities);
        names.Set(entities.Create(), new EntityId(9), "First");
        Entity second = entities.Create();

        Action twice = () => names.Set(second, new EntityId(9), "Second");

        twice.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void RemovingForgetsBoth()
    {
        EntityManager entities = new EntityManager();
        EntityNames names = new EntityNames(entities);
        Entity a = entities.Create();
        Entity b = entities.Create();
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
        EntityManager entities = new EntityManager();
        EntityNames names = new EntityNames(entities);
        Entity a = entities.Create();
        Entity b = entities.Create();
        names.Set(a, new EntityId(10), "A");
        names.Set(b, new EntityId(20), "B");

        names.RemoveDestroyed(new Entity[] { a, new Entity(5, 1) });

        names.Count.Should().Be(1);
        names.Find(new EntityId(20)).Should().Be(b);
    }

    [Fact]
    public void ADestroyedEntitysIdIsFreeAtOnce()
    {
        EntityManager entities = new EntityManager();
        EntityNames names = new EntityNames(entities);
        Entity old = entities.Create();
        names.Set(old, new EntityId(10), "Old");

        entities.Destroy(old);
        Entity between = names.Find(new EntityId(10));
        Entity again = entities.Create();
        names.Set(again, new EntityId(10), "Again");
        EntityId kept = names.GetId(old);
        names.RemoveDestroyed(entities.Destroyed);

        between.IsNone.Should().BeTrue();
        kept.Should().Be(new EntityId(10), "the frame's end still asks for it");
        names.Find(new EntityId(10)).Should().Be(again);
        names.Count.Should().Be(1);
    }
}
