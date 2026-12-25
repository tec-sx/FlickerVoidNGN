using System.Numerics;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Threads;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Physics.Triggers;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Physics.Tests;

/// <summary>A physics world over its own entities and transforms, with a floor, boxes and balls on demand, stepped by the test's clock.</summary>
public sealed class PhysicsManagerTestsBuilder : IDisposable
{
    private int _workers;
    private ThreadManager? _threads;
    private PhysicsManager? _physics;

    public PhysicsManagerTestsBuilder()
    {
        Tags = new TagRegistry();
        EntityTags = new TagTable(Tags, new RuleChanges());
        Entities = new EntityManager();
        Transforms = new TransformManager();
        Names = new EntityNames(Entities);
        Kinds = new ComponentKinds();
        LogOptions options = new LogOptions();
        options.Outputs = new ILogOutput[] { Output };
        Log = new Log(options);
    }

    public TagRegistry Tags { get; }

    public TagTable EntityTags { get; }

    public EntityManager Entities { get; }

    public TransformManager Transforms { get; }

    public EntityNames Names { get; }

    public ComponentKinds Kinds { get; }

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(16, 4096);

    public Log Log { get; }

    /// <summary>The floor <see cref="Floor"/> made last.</summary>
    public Entity FloorEntity { get; private set; }

    public PhysicsManager Physics
    {
        get
        {
            return _physics ?? throw new InvalidOperationException("Build first.");
        }
    }

    /// <summary>The volumes whose shapes triggers without their own take.</summary>
    public VolumeShapes Volumes { get; } = new VolumeShapes();

    public PhysicsManagerTestsBuilder WithWorkers(int workers)
    {
        _workers = workers;
        return this;
    }

    public PhysicsManager Build()
    {
        _threads = new ThreadManager(_workers, Log.Category("Threads"));
        Kinds.Register(new VolumeShapeKind(Volumes));
        _physics = new PhysicsManager(Transforms, Names, Kinds, Volumes, Tags, EntityTags, _threads, Log.Category("Physics"));
        return _physics;
    }

    /// <summary>An entity with a place and nothing else.</summary>
    public Entity Place(Vector3 position)
    {
        return Place(position, Quaternion.Identity, Entity.None);
    }

    public Entity Place(Vector3 position, Quaternion rotation, Entity parent)
    {
        Entity entity = Entities.Create();
        Transform local = Transform.Identity;
        local.Position = position;
        local.Rotation = rotation;
        Transforms.Add(entity, local, parent);
        return entity;
    }

    /// <summary>A still box 100 m across whose top is at height 0.</summary>
    public Entity Floor()
    {
        Entity floor = Place(new Vector3(0, -0.5f, 0));
        ShapeHandle shape = Physics.Shapes.AddBox(new Vector3(50, 0.5f, 50));
        Physics.AddBody(floor, BodyDescription.Of(BodyKindType.Static, shape));
        FloorEntity = floor;
        return floor;
    }

    public Entity Box(Vector3 position, BodyKindType kind)
    {
        return Box(position, kind, new Vector3(0.5f), PhysicsLayerType.Moving, 0);
    }

    public Entity Box(Vector3 position, BodyKindType kind, Vector3 halfSize, PhysicsLayerType layer, float mass)
    {
        Entity box = Place(position);
        ShapeHandle shape = Physics.Shapes.AddBox(halfSize);
        BodyDescription description = BodyDescription.Of(kind, shape);
        description.Layer = layer;
        description.Mass = mass;
        Physics.AddBody(box, description);
        return box;
    }

    /// <summary>A box of 0.4 m on the Loose layer, laid down asleep.</summary>
    public Entity LooseBox(Vector3 position)
    {
        Entity box = Place(position);
        ShapeHandle shape = Physics.Shapes.AddBox(new Vector3(0.2f));
        BodyDescription description = BodyDescription.Of(BodyKindType.Dynamic, shape);
        description.Layer = PhysicsLayerType.Loose;
        description.Mass = 10;
        description.StartsAsleep = true;
        Physics.AddBody(box, description);
        Physics.Shapes.Release(shape);
        return box;
    }

    public Entity Ball(Vector3 position, float radius)
    {
        Entity ball = Place(position);
        ShapeHandle shape = Physics.Shapes.AddSphere(radius);
        Physics.AddBody(ball, BodyDescription.Of(BodyKindType.Dynamic, shape));
        return ball;
    }

    /// <summary>Frames of one step each for the seconds given, as a game at 60 frames a second would run them.</summary>
    public void Run(float seconds)
    {
        int frames = (int)MathF.Round(seconds / PhysicsManager.StepSeconds);
        for (int i = 0; i < frames; i++)
        {
            Physics.Step(PhysicsManager.StepSeconds);
            Transforms.UpdateWorld();
        }
    }

    /// <summary>Every contact event from a run of the seconds given.</summary>
    public List<ContactEvent> RunAndListen(float seconds)
    {
        List<ContactEvent> heard = new List<ContactEvent>();
        int frames = (int)MathF.Round(seconds / PhysicsManager.StepSeconds);
        for (int i = 0; i < frames; i++)
        {
            Physics.Step(PhysicsManager.StepSeconds);
            Transforms.UpdateWorld();
            heard.AddRange(Physics.Contacts.ToArray());
        }

        return heard;
    }

    public void Dispose()
    {
        _physics?.Dispose();
        _threads?.Dispose();
        Log.Dispose();
    }
}
