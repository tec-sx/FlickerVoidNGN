using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Entities;

public class EntityManagerTests
{
    [Fact]
    public void GivesOutLiveEntitiesOfTheFirstGeneration()
    {
        EntityManager entities = new EntityManagerTestsBuilder().Build();

        Entity first = entities.Create();
        Entity second = entities.Create();

        first.Should().NotBe(second);
        first.Generation.Should().Be(1);
        entities.IsAlive(first).Should().BeTrue();
        entities.IsAlive(second).Should().BeTrue();
        entities.Count.Should().Be(2);
    }

    [Fact]
    public void NoneIsNeverAlive()
    {
        EntityManager entities = new EntityManagerTestsBuilder().Build();
        entities.Create();

        entities.IsAlive(Entity.None).Should().BeFalse();
    }

    [Fact]
    public void ADestroyedEntityIsDeadAtOnce()
    {
        EntityManager entities = new EntityManagerTestsBuilder().Build();
        Entity entity = entities.Create();

        entities.Destroy(entity);

        entities.IsAlive(entity).Should().BeFalse();
        entities.Count.Should().Be(0);
        entities.Destroyed.ToArray().Should().Equal(entity);
    }

    [Fact]
    public void DestroyingTwiceListsItOnce()
    {
        EntityManager entities = new EntityManagerTestsBuilder().Build();
        Entity entity = entities.Create();

        entities.Destroy(entity);
        entities.Destroy(entity);

        entities.Destroyed.Length.Should().Be(1);
        entities.Count.Should().Be(0);
    }

    [Fact]
    public void SweepEmptiesTheDestroyedList()
    {
        EntityManager entities = new EntityManagerTestsBuilder().Build();
        Entity entity = entities.Create();
        entities.Destroy(entity);

        entities.Sweep();

        entities.Destroyed.Length.Should().Be(0);
        entities.IsAlive(entity).Should().BeFalse();
    }

    [Fact]
    public void AFreedIndexWaitsBehind1024Others()
    {
        EntityManager entities = new EntityManagerTestsBuilder().Build();
        Entity first = entities.Create();
        entities.Destroy(first);
        entities.Sweep();

        Entity[] made = new Entity[EntityManager.ReuseAfter];
        entities.Create(made);
        bool reused = false;
        for (int i = 0; i < made.Length; i++)
        {
            reused |= made[i].Index == first.Index;
        }

        reused.Should().BeFalse();
    }

    [Fact]
    public void AReusedIndexComesBackInItsNextGeneration()
    {
        EntityManager entities = new EntityManagerTestsBuilder().Build();
        Entity[] batch = new Entity[EntityManager.ReuseAfter + 1];
        entities.Create(batch);
        for (int i = 0; i < batch.Length; i++)
        {
            entities.Destroy(batch[i]);
        }

        entities.Sweep();
        Entity again = entities.Create();

        again.Index.Should().Be(batch[0].Index);
        again.Generation.Should().Be(2);
        entities.IsAlive(again).Should().BeTrue();
        entities.IsAlive(batch[0]).Should().BeFalse();
    }

    [Fact]
    public void TheGenerationSkipsZeroWhenItWrapsRound()
    {
        EntityManager entities = new EntityManagerTestsBuilder().WithCapacity(2048).Build();
        int lives = 0;
        int previous = 0;
        bool wrapped = false;
        bool sawZero = false;
        while (lives < 257)
        {
            Entity entity = entities.Create();
            if (entity.Index == 0)
            {
                sawZero |= entity.Generation == 0;
                wrapped |= previous == 255 && entity.Generation == 1;
                previous = entity.Generation;
                lives++;
            }

            entities.Destroy(entity);
            entities.Sweep();
        }

        sawZero.Should().BeFalse();
        wrapped.Should().BeTrue();
    }

    [Fact]
    public void CreatesABatch()
    {
        EntityManager entities = new EntityManagerTestsBuilder().WithCapacity(2).Build();
        Entity[] batch = new Entity[100];

        entities.Create(batch);

        entities.Count.Should().Be(100);
        for (int i = 0; i < batch.Length; i++)
        {
            entities.IsAlive(batch[i]).Should().BeTrue();
        }

        batch.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void EntitiesStartActive()
    {
        EntityManager entities = new EntityManagerTestsBuilder().Build();
        Entity entity = entities.Create();

        entities.IsActive(entity).Should().BeTrue();
        entities.ActiveChanged.Length.Should().Be(0);
    }

    [Fact]
    public void ListsAChangeOfActiveOnceUntilTheSweep()
    {
        EntityManager entities = new EntityManagerTestsBuilder().Build();
        Entity entity = entities.Create();

        entities.SetActive(entity, false);
        entities.SetActive(entity, true);
        entities.SetActive(entity, false);

        entities.IsActive(entity).Should().BeFalse();
        entities.ActiveChanged.ToArray().Should().Equal(entity);

        entities.Sweep();

        entities.ActiveChanged.Length.Should().Be(0);
        entities.IsActive(entity).Should().BeFalse();
    }

    [Fact]
    public void SettingTheSameActiveStateListsNothing()
    {
        EntityManager entities = new EntityManagerTestsBuilder().Build();
        Entity entity = entities.Create();

        entities.SetActive(entity, true);

        entities.ActiveChanged.Length.Should().Be(0);
    }

    [Fact]
    public void ADeadEntityIsNeverActive()
    {
        EntityManager entities = new EntityManagerTestsBuilder().Build();
        Entity entity = entities.Create();
        entities.Destroy(entity);

        entities.SetActive(entity, true);

        entities.IsActive(entity).Should().BeFalse();
    }

    [Fact]
    public void AReusedIndexStartsActive()
    {
        EntityManager entities = new EntityManagerTestsBuilder().Build();
        Entity[] batch = new Entity[EntityManager.ReuseAfter + 1];
        entities.Create(batch);
        entities.SetActive(batch[0], false);
        for (int i = 0; i < batch.Length; i++)
        {
            entities.Destroy(batch[i]);
        }

        entities.Sweep();
        Entity again = entities.Create();

        again.Index.Should().Be(batch[0].Index);
        entities.IsActive(again).Should().BeTrue();
    }
}
