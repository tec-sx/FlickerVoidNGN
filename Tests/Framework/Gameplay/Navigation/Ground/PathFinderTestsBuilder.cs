using System.Numerics;
using Straylight.Engine.Managers.Threads;
using Straylight.Engine.Services.Logging;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Navigation.Ground;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Gameplay.Physics.Bodies;
using Straylight.Framework.Gameplay.Physics.Shapes;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Navigation.Tests.Ground;

/// <summary>A physics world with floors, boxes and ramps on demand, and a path finder over it, stepped together as a game would step them.</summary>
public sealed class PathFinderTestsBuilder : IDisposable
{
    private int _workers;
    private ThreadManager? _threads;
    private PhysicsManager? _physics;
    private PathFinder? _paths;

    public PathFinderTestsBuilder()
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

    public NavigationOptions Options { get; } = new NavigationOptions();

    public ThreadManager Threads
    {
        get
        {
            return _threads ?? throw new InvalidOperationException("Build first.");
        }
    }

    public PhysicsManager Physics
    {
        get
        {
            return _physics ?? throw new InvalidOperationException("Build first.");
        }
    }

    public PathFinder Paths
    {
        get
        {
            return _paths ?? throw new InvalidOperationException("Build first.");
        }
    }

    public PathFinderTestsBuilder WithWorkers(int workers)
    {
        _workers = workers;
        return this;
    }

    public PathFinder Build()
    {
        _threads = new ThreadManager(_workers, Log.Category("Threads"));
        _physics = new PhysicsManager(Transforms, Names, Kinds, new VolumeShapes(), Tags, EntityTags, _threads, Log.Category("Physics"));
        _paths = new PathFinder(_physics, _threads, Options, Log.Category("Navigation"));
        return _paths;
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

    /// <summary>A still box whose top is at the height given, its middle at x and z.</summary>
    public Entity Floor(float x, float z, float halfX, float halfZ, float top)
    {
        return Box(new Vector3(x, top - 0.25f, z), new Vector3(halfX, 0.25f, halfZ));
    }

    public Entity Box(Vector3 middle, Vector3 halfSize)
    {
        return Box(middle, halfSize, Quaternion.Identity);
    }

    /// <summary>A box that is moved from place to place and that ways go round, its place its middle.</summary>
    public Entity Cart(Vector3 middle, Vector3 halfSize)
    {
        Entity cart = Place(middle, Quaternion.Identity);
        BodyDescription description = BodyDescription.Of(BodyKindType.Kinematic, Physics.Shapes.AddBox(halfSize));
        description.IsObstacle = true;
        Physics.AddBody(cart, description);
        return cart;
    }

    public Entity Box(Vector3 middle, Vector3 halfSize, Quaternion rotation)
    {
        Entity box = Place(middle, rotation);
        ShapeHandle shape = Physics.Shapes.AddBox(halfSize);
        Physics.AddBody(box, BodyDescription.Of(BodyKindType.Static, shape));
        return box;
    }

    /// <summary>A board tilted about z, rising toward +x from the low end to the high one.</summary>
    public Entity Ramp(Vector3 low, Vector3 high, float halfWidth)
    {
        Vector3 along = high - low;
        float length = along.Length();
        float angle = MathF.Atan2(along.Y, along.X);
        Quaternion tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
        Vector3 up = Vector3.Transform(Vector3.UnitY, tilt);
        Vector3 middle = (low + high) * 0.5f - up * 0.1f;
        return Box(middle, new Vector3(length * 0.5f, 0.1f, halfWidth), tilt);
    }

    /// <summary>One frame: a physics step, then the path finder's update.</summary>
    public void Frame()
    {
        Physics.Step(PhysicsManager.StepSeconds);
        Transforms.UpdateWorld();
        Paths.Update(PhysicsManager.StepSeconds);
    }

    public void Run(float seconds)
    {
        int frames = (int)MathF.Round(seconds / PhysicsManager.StepSeconds);
        for (int i = 0; i < frames; i++)
        {
            Frame();
        }
    }

    /// <summary>Frames until no tile waits or is being built, with a little time between for the threads that build them.</summary>
    public void RunUntilBuilt()
    {
        Frame();
        int frames = 0;
        while (Paths.IsBuilding && frames < 5000)
        {
            Thread.Sleep(1);
            Frame();
            frames++;
        }

        Paths.IsBuilding.Should().BeFalse();
    }

    public Vector3[] FindPath(Vector3 from, Vector3 to)
    {
        Vector3[] points = new Vector3[512];
        int count = Paths.FindPath(from, to, points);
        return points.AsSpan(0, count).ToArray();
    }

    /// <summary>The path's length seen from above.</summary>
    public static float LengthAcross(Vector3[] points)
    {
        float length = 0;
        for (int i = 1; i < points.Length; i++)
        {
            Vector2 a = new Vector2(points[i - 1].X, points[i - 1].Z);
            Vector2 b = new Vector2(points[i].X, points[i].Z);
            length += Vector2.Distance(a, b);
        }

        return length;
    }

    /// <summary>True when every stretch of the path, sampled every 5 cm, keeps out of the box seen from above, grown by the margin.</summary>
    public static bool KeepsOutOf(Vector3[] points, Vector2 min, Vector2 max, float margin)
    {
        for (int i = 1; i < points.Length; i++)
        {
            Vector3 a = points[i - 1];
            Vector3 b = points[i];
            int samples = Math.Max(1, (int)(Vector3.Distance(a, b) / 0.05f));
            for (int s = 0; s <= samples; s++)
            {
                Vector3 p = Vector3.Lerp(a, b, s / (float)samples);
                if (p.X > min.X - margin && p.X < max.X + margin && p.Z > min.Y - margin && p.Z < max.Y + margin)
                {
                    return false;
                }
            }
        }

        return true;
    }

    public void Dispose()
    {
        _physics?.Dispose();
        _threads?.Dispose();
        Log.Dispose();
    }
}
