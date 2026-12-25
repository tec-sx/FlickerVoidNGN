using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Entities;

public sealed class TransformManagerTestsBuilder
{
    private readonly EntityManager _entities = new EntityManager(16);
    private int _capacity = 4;

    public EntityManager Entities
    {
        get
        {
            return _entities;
        }
    }

    public TransformManagerTestsBuilder WithCapacity(int capacity)
    {
        _capacity = capacity;
        return this;
    }

    public TransformManager Build()
    {
        return new TransformManager(_capacity);
    }

    /// <summary>A new entity placed at <paramref name="position"/> under <paramref name="parent"/>.</summary>
    public Entity Place(TransformManager transforms, Vector3 position, Entity parent)
    {
        Entity entity = _entities.Create();
        Transform local = Transform.Identity;
        local.Position = position;
        transforms.Add(entity, in local, parent);
        return entity;
    }
}
