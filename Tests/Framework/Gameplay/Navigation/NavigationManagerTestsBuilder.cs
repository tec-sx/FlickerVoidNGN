using System.Numerics;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Threads;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Navigation.Perception;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Navigation.Tests;

/// <summary>A Navigation Manager over its own physics world, with floors, boxes, walkers and watchers on demand, stepped as a game steps them.</summary>
public sealed class NavigationManagerTestsBuilder : IDisposable
{
    private int _workers;
    private ThreadManager? _threads;
    private PhysicsManager? _physics;
    private NavigationManager? _navigation;

    public NavigationManagerTestsBuilder()
    {
        Tags = new TagRegistry();
        Person = Tags.Declare("Perceivable.Person");
        Thing = Tags.Declare("Perceivable.Thing");
        Footstep = Tags.Declare("Noise.Footstep");
        EntityTags = new TagTable(Tags, new RuleChanges());
        Entities = new EntityManager();
        Transforms = new TransformManager();
        Names = new EntityNames(Entities);
        Kinds = new ComponentKinds();
        Tasks = new BehaviourTaskTypes();
        LogOptions options = new LogOptions();
        options.Outputs = new ILogOutput[] { Output };
        Log = new Log(options);
    }

    public TagRegistry Tags { get; }

    public Tag Person { get; }

    public Tag Thing { get; }

    public Tag Footstep { get; }

    public TagTable EntityTags { get; }

    public EntityManager Entities { get; }

    public TransformManager Transforms { get; }

    public EntityNames Names { get; }

    public ComponentKinds Kinds { get; }

    public BehaviourTaskTypes Tasks { get; }

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(16, 4096);

    public Log Log { get; }

    public NavigationOptions Options { get; } = new NavigationOptions();

    /// <summary>Seconds a frame lasts.</summary>
    public float FrameSeconds { get; set; } = PhysicsManager.StepSeconds;

    public PhysicsManager Physics
    {
        get
        {
            return _physics ?? throw new InvalidOperationException("Build first.");
        }
    }

    public NavigationManager Navigation
    {
        get
        {
            return _navigation ?? throw new InvalidOperationException("Build first.");
        }
    }

    public NavigationManagerTestsBuilder WithWorkers(int workers)
    {
        _workers = workers;
        return this;
    }

    public NavigationManager Build()
    {
        _threads = new ThreadManager(_workers, Log.Category("Threads"));
        _physics = new PhysicsManager(Transforms, Names, Kinds, new VolumeShapes(), Tags, EntityTags, _threads, Log.Category("Physics"));
        _navigation = new NavigationManager(Transforms, Kinds, Tasks, Tags, _physics, _threads, Options, Log.Category("Navigation"));
        return _navigation;
    }

    public Entity Place(Vector3 position)
    {
        return Place(position, Quaternion.Identity);
    }

    public Entity Place(Vector3 position, Quaternion rotation)
    {
        Entity entity = Entities.Create();
        Transform local = Transform.Identity;
        local.Position = position;
        local.Rotation = rotation;
        Transforms.Add(entity, local, Entity.None);
        return entity;
    }

    /// <summary>A still box whose top is at height 0, 2 half sizes across.</summary>
    public Entity Floor(float halfX, float halfZ)
    {
        return Box(new Vector3(0, -0.25f, 0), new Vector3(halfX, 0.25f, halfZ));
    }

    public Entity Box(Vector3 middle, Vector3 halfSize)
    {
        return Box(middle, halfSize, Quaternion.Identity);
    }

    public Entity Box(Vector3 middle, Vector3 halfSize, Quaternion rotation)
    {
        Entity box = Place(middle, rotation);
        ShapeHandle shape = Physics.Shapes.AddBox(halfSize);
        Physics.AddBody(box, BodyDescription.Of(BodyKindType.Static, shape));
        return box;
    }

    /// <summary>A mover with no body, its place at its feet, walking at the speed given.</summary>
    public Entity Walker(Vector3 feet, float speed)
    {
        Entity walker = Place(feet);
        Navigation.Movers.Add(walker, MoverDescription.Of(speed));
        return walker;
    }

    /// <summary>A mover with an upright kinematic capsule 1.8 m tall round its middle, its place 0.9 m over its feet.</summary>
    public Entity BodyWalker(Vector3 feet, float speed)
    {
        Entity walker = Place(feet + new Vector3(0, 0.9f, 0));
        ShapeHandle capsule = Physics.Shapes.AddCapsule(0.3f, 1.8f);
        BodyDescription body = BodyDescription.Of(BodyKindType.Kinematic, capsule);
        body.Layer = PhysicsLayerType.Character;
        Physics.AddBody(walker, body);
        MoverDescription description = MoverDescription.Of(speed);
        description.GroundOffset = 0.9f;
        Navigation.Movers.Add(walker, description);
        return walker;
    }

    /// <summary>A perceiver facing the way given on the ground, with the senses given.</summary>
    public Entity Watcher(Vector3 feet, Vector3 facing, in PerceiverDescription senses)
    {
        float yaw = MathF.Atan2(facing.X, facing.Z);
        Entity watcher = Place(feet, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw));
        Navigation.Perception.AddPerceiver(watcher, senses);
        return watcher;
    }

    /// <summary>One frame: a physics step, then the navigation's update.</summary>
    public void Frame()
    {
        Physics.Step(FrameSeconds);
        Navigation.Update(FrameSeconds);
        Transforms.UpdateWorld();
    }

    public void Run(float seconds)
    {
        int frames = (int)MathF.Round(seconds / FrameSeconds);
        for (int i = 0; i < frames; i++)
        {
            Frame();
        }
    }

    /// <summary>Frames until the mover is listed as arrived, at most the seconds given; the seconds it took, or -1.</summary>
    public float RunUntilArrived(Entity mover, float most)
    {
        int frames = (int)MathF.Round(most / FrameSeconds);
        for (int i = 1; i <= frames; i++)
        {
            Frame();
            ReadOnlySpan<MoverEvent> arrived = Navigation.Movers.Arrived;
            for (int a = 0; a < arrived.Length; a++)
            {
                if (arrived[a].Entity == mover)
                {
                    return i * FrameSeconds;
                }
            }
        }

        return -1;
    }

    /// <summary>The mover's feet after each frame until it arrives, at most the seconds given.</summary>
    public List<Vector3> Track(Entity mover, float most)
    {
        List<Vector3> places = new List<Vector3>();
        int frames = (int)MathF.Round(most / FrameSeconds);
        float offset = Navigation.Movers.GetDescription(mover).GroundOffset;
        for (int i = 0; i < frames; i++)
        {
            Frame();
            Vector3 feet = Transforms.GetWorldPosition(mover) - new Vector3(0, offset, 0);
            places.Add(feet);
            if (Navigation.Movers.GetState(mover) != MoverStateType.Walking)
            {
                break;
            }
        }

        return places;
    }

    public static Vector3 Forward(Quaternion rotation)
    {
        return Vector3.Transform(Vector3.UnitZ, rotation);
    }

    public void Dispose()
    {
        _physics?.Dispose();
        _threads?.Dispose();
        Log.Dispose();
    }
}
