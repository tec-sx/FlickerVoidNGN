using System.Numerics;

using Arch.Core;
using Arch.System;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.Samples.CrowdLegacy;

/// <summary>
/// Keeps a crowd of walking foxes on the plane: <see cref="Count"/> of them in a square that grows with their number, each
/// walking its own way at a pace of its own from a random place and turning back at the square's edge, the first
/// <see cref="Full"/> posed into buffers of their own and the rest drawn as instanced skins. The camera looks down on the square
/// from the south, framing it as it grows or shrinks.
/// </summary>
public sealed class CrowdSystem : ISystem<GameTime>
{
    public const string Mesh = "Fox.glb";

    private const string Walk = Mesh + "#Walk";

    /// <summary>The fox's model is in centimetres and a little large; this makes it about a metre long.</summary>
    private const float Scale = 0.012f;

    /// <summary>Metres of the square's side for each walker along it.</summary>
    private const float Spacing = 2;

    /// <summary>How far the camera looks down, in radians.</summary>
    private const float Pitch = -0.9f;

    private readonly World _world;
    private readonly Entity _camera;
    private readonly List<Entity> _walkers = [];
    private readonly Random _random = new(7);
    private int _full = -1;
    private float _half;

    public CrowdSystem(World world, Entity camera)
    {
        _world = world;
        _camera = camera;
    }

    /// <summary>How many walk.</summary>
    public int Count { get; set; } = 2_000;

    /// <summary>How many of them, the first ones, are posed into buffers of their own; the rest are instanced skins.</summary>
    public int Full { get; set; } = 20;

    /// <summary>How fast a fox of the usual pace walks, in metres per second.</summary>
    public float Speed { get; set; } = 0.5f;

    public void Initialize()
    {
    }

    public void BeforeUpdate(in GameTime t)
    {
    }

    public void Update(in GameTime t)
    {
        Resize();
        if (t.Paused)
        {
            return;
        }

        float seconds = (float)t.Elapsed.TotalSeconds;
        foreach (Entity walker in _walkers)
        {
            Step(walker, seconds);
        }
    }

    public void AfterUpdate(in GameTime t)
    {
    }

    public void Dispose()
    {
    }

    // Walks a fox forward at its pace, turning it back where it would leave the square; one left outside a shrunk square walks back in.
    private void Step(Entity walker, float seconds)
    {
        float pace = _world.Get<Animator>(walker).Speed;
        ref Transform transform = ref _world.Get<Transform>(walker);
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, transform.Rotation);
        Vector3 now = transform.Position;
        Vector3 next = now + (forward * (Speed * pace * seconds));
        if (Leaves(next.X, now.X) || Leaves(next.Z, now.Z))
        {
            Quaternion back = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
            Quaternion turned = transform.Rotation * back;
            transform.Rotation = Quaternion.Normalize(turned);
            return;
        }

        transform.Position = next;
    }

    private bool Leaves(float next, float now) => MathF.Abs(next) > _half && MathF.Abs(next) > MathF.Abs(now);

    // Adds or removes foxes to match the count, gives the full ones their own buffers and frames the square.
    private void Resize()
    {
        int count = Math.Max(0, Count);
        if (count == _walkers.Count && Full == _full)
        {
            return;
        }

        float along = MathF.Sqrt(count);
        _half = MathF.Max(1, along * Spacing / 2);
        while (_walkers.Count > count)
        {
            int last = _walkers.Count - 1;
            _world.Destroy(_walkers[last]);
            _walkers.RemoveAt(last);
        }

        while (_walkers.Count < count)
        {
            Entity walker = Spawn();
            _walkers.Add(walker);
        }

        for (int index = 0; index < _walkers.Count; index++)
        {
            Entity walker = _walkers[index];
            bool instanced = _world.Has<InstancedSkin>(walker);
            if (index < Full && instanced)
            {
                _world.Remove<InstancedSkin>(walker);
            }
            else if (index >= Full && !instanced)
            {
                _world.Add(walker, new InstancedSkin());
            }
        }

        _full = Full;
        FrameCamera();
    }

    private Entity Spawn()
    {
        float x = ((_random.NextSingle() * 2) - 1) * _half;
        float z = ((_random.NextSingle() * 2) - 1) * _half;
        float yaw = _random.NextSingle() * MathF.Tau;
        float pace = 0.85f + (_random.NextSingle() * 0.3f);
        Transform transform = new()
        {
            Position = new Vector3(x, 0, z),
            Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw),
            Scale = new Vector3(Scale),
        };
        MeshRenderer renderer = new() { Mesh = Mesh };
        Animator animator = new() { Plays = { [Animator.FullBody] = Walk }, Speed = pace, MeasureMotion = false };
        return _world.Create(transform, renderer, animator);
    }

    private void FrameCamera()
    {
        float side = _half * 2;
        float distance = side + 20;
        Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, Pitch);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation);
        ref Transform transform = ref _world.Get<Transform>(_camera);
        transform.Position = -forward * distance;
        transform.Rotation = rotation;
        ref Camera camera = ref _world.Get<Camera>(_camera);
        camera.Projection = CameraProjection.Orthographic;
        camera.OrthographicHeight = (side * MathF.Sin(-Pitch)) + 4;
        camera.FarPlane = distance * 3;
    }
}
