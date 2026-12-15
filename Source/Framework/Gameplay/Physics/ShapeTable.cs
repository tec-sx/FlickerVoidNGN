using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Common;
using Straylight.Framework.Entities;
using Jolt = JoltPhysicsSharp;

namespace Straylight.Framework.Gameplay.Physics;

/// <summary>
/// The collision shapes, shared between bodies: a hundred crates of one size are one shape. Releasing a shape forgets it; the bodies
/// made with it keep it until they are removed, as Jolt counts who holds a shape.
/// </summary>
public sealed class ShapeTable : IDisposable
{
    private const float ConvexRadius = 0.05f;

    private readonly HandleMap _map;
    private Jolt.Shape?[] _shapes;
    private Jolt.BodyCreationSettings?[] _settings;
    private ShapeKindType[] _kinds;
    private Vector3[] _sizes;
    private readonly List<Jolt.Shape> _released = new List<Jolt.Shape>();

    internal ShapeTable()
    {
        _map = new HandleMap(64);
        _shapes = new Jolt.Shape?[_map.Capacity];
        _settings = new Jolt.BodyCreationSettings?[_map.Capacity];
        _kinds = new ShapeKindType[_map.Capacity];
        _sizes = new Vector3[_map.Capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>A box of these half sizes about the body's place.</summary>
    public ShapeHandle AddBox(Vector3 halfSize)
    {
        float smallest = MathF.Min(halfSize.X, MathF.Min(halfSize.Y, halfSize.Z));
        if (!(smallest > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(halfSize), "A box's half sizes are more than 0.");
        }

        float radius = MathF.Min(ConvexRadius, smallest);
        Jolt.BoxShape shape = new Jolt.BoxShape(halfSize, radius);
        return Keep(shape, ShapeKindType.Box, halfSize);
    }

    public ShapeHandle AddSphere(float radius)
    {
        if (!(radius > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(radius), "A sphere's radius is more than 0.");
        }

        Jolt.SphereShape shape = new Jolt.SphereShape(radius);
        return Keep(shape, ShapeKindType.Sphere, new Vector3(radius, 0, 0));
    }

    /// <summary>An upright capsule <paramref name="height"/> tall from end to end, about the body's place; one no taller than its width is a sphere.</summary>
    public ShapeHandle AddCapsule(float radius, float height)
    {
        if (!(radius > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(radius), "A capsule's radius is more than 0.");
        }

        float halfCylinder = height * 0.5f - radius;
        if (halfCylinder <= 0)
        {
            Jolt.SphereShape sphere = new Jolt.SphereShape(radius);
            return Keep(sphere, ShapeKindType.Sphere, new Vector3(radius, 0, 0));
        }

        Jolt.CapsuleShape shape = new Jolt.CapsuleShape(halfCylinder, radius);
        return Keep(shape, ShapeKindType.Capsule, new Vector3(radius, height, 0));
    }

    /// <summary>The smallest convex shape holding the points.</summary>
    public ShapeHandle AddHull(ReadOnlySpan<Vector3> points)
    {
        if (points.Length < 4)
        {
            throw new ArgumentException("A hull needs at least four points.", nameof(points));
        }

        Jolt.ConvexHullShapeSettings settings = new Jolt.ConvexHullShapeSettings(points, ConvexRadius);
        try
        {
            Jolt.Shape shape = settings.Create();
            return Keep(shape, ShapeKindType.Hull, Vector3.Zero);
        }
        finally
        {
            settings.Dispose();
        }
    }

    /// <summary>Triangles, three indices each, for ground and walls that never move: only static and kinematic bodies take them.</summary>
    public ShapeHandle AddTriangles(ReadOnlySpan<Vector3> points, ReadOnlySpan<int> indices)
    {
        if (indices.Length < 3 || indices.Length % 3 != 0)
        {
            throw new ArgumentException("Triangles take three indices each.", nameof(indices));
        }

        Vector3[] vertices = points.ToArray();
        Jolt.IndexedTriangle[] triangles = new Jolt.IndexedTriangle[indices.Length / 3];
        for (int t = 0; t < triangles.Length; t++)
        {
            int a = indices[t * 3];
            int b = indices[t * 3 + 1];
            int c = indices[t * 3 + 2];
            if ((uint)a >= (uint)vertices.Length || (uint)b >= (uint)vertices.Length || (uint)c >= (uint)vertices.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(indices), "An index names no point.");
            }

            triangles[t] = new Jolt.IndexedTriangle(in a, in b, in c, 0, 0);
        }

        Jolt.MeshShapeSettings settings = new Jolt.MeshShapeSettings(vertices, triangles);
        try
        {
            Jolt.Shape shape = settings.Create();
            return Keep(shape, ShapeKindType.Triangles, Vector3.Zero);
        }
        finally
        {
            settings.Dispose();
        }
    }

    /// <summary>Shapes put together, each at its place about the body's (the places' scales are not used).</summary>
    public ShapeHandle AddCompound(ReadOnlySpan<ShapeHandle> shapes, ReadOnlySpan<Transform> places)
    {
        if (shapes.Length == 0 || shapes.Length != places.Length)
        {
            throw new ArgumentException("A compound takes one place for each of at least one shape.", nameof(places));
        }

        Jolt.StaticCompoundShapeSettings settings = new Jolt.StaticCompoundShapeSettings();
        try
        {
            for (int i = 0; i < shapes.Length; i++)
            {
                Jolt.Shape part = Get(shapes[i]);
                Vector3 position = places[i].Position;
                Quaternion rotation = places[i].Rotation;
                settings.AddShape(in position, in rotation, part, 0);
            }

            Jolt.Shape shape = settings.Create();
            return Keep(shape, ShapeKindType.Compound, Vector3.Zero);
        }
        finally
        {
            settings.Dispose();
        }
    }

    public bool Contains(ShapeHandle shape)
    {
        return _map.Contains(shape.Value);
    }

    public ShapeKindType GetKind(ShapeHandle shape)
    {
        return _kinds[SlotOf(shape)];
    }

    /// <summary>A box's half sizes; a sphere's radius in X; a capsule's radius in X and height in Y; nothing for the rest.</summary>
    public Vector3 GetSize(ShapeHandle shape)
    {
        return _sizes[SlotOf(shape)];
    }

    /// <summary>Forgets the shape; the bodies made with it keep it.</summary>
    public void Release(ShapeHandle shape)
    {
        int slot = _map.GetSlot(shape.Value);
        if (slot < 0)
        {
            return;
        }

        Jolt.Shape? kept = _shapes[slot];
        Jolt.BodyCreationSettings? settings = _settings[slot];
        _map.Remove(shape.Value, out int gap, out int moved);
        _shapes[gap] = _shapes[moved];
        _settings[gap] = _settings[moved];
        _kinds[gap] = _kinds[moved];
        _sizes[gap] = _sizes[moved];
        _shapes[moved] = null;
        _settings[moved] = null;
        settings?.Dispose();
        if (kept is not null)
        {
            // Disposed with the table, as a body made with it may still hold Jolt's shape through the wrapper.
            _released.Add(kept);
        }
    }

    public void Dispose()
    {
        for (int slot = 0; slot < _map.Count; slot++)
        {
            _settings[slot]?.Dispose();
            _shapes[slot]?.Dispose();
        }

        for (int i = 0; i < _released.Count; i++)
        {
            _released[i].Dispose();
        }

        _released.Clear();
    }

    internal Jolt.Shape Get(ShapeHandle shape)
    {
        Jolt.Shape? kept = _shapes[SlotOf(shape)];
        if (kept is null)
        {
            throw new InvalidOperationException("The shape was released.");
        }

        return kept;
    }

    /// <summary>The settings bodies of this shape are made from, made once and set again for each body.</summary>
    internal Jolt.BodyCreationSettings GetSettings(ShapeHandle shape)
    {
        int slot = SlotOf(shape);
        Jolt.BodyCreationSettings? settings = _settings[slot];
        if (settings is null)
        {
            Jolt.Shape kept = Get(shape);
            Vector3 origin = Vector3.Zero;
            Quaternion identity = Quaternion.Identity;
            Jolt.ObjectLayer layer = new Jolt.ObjectLayer(0);
            settings = new Jolt.BodyCreationSettings(kept, in origin, in identity, Jolt.MotionType.Static, layer);
            _settings[slot] = settings;
        }

        return settings;
    }

    private int SlotOf(ShapeHandle shape)
    {
        int slot = _map.GetSlot(shape.Value);
        if (slot < 0)
        {
            throw new KeyNotFoundException("The shape was released or never made.");
        }

        return slot;
    }

    private ShapeHandle Keep(Jolt.Shape shape, ShapeKindType kind, Vector3 size)
    {
        Handle handle = _map.Add();
        if (_shapes.Length < _map.Capacity)
        {
            Array.Resize(ref _shapes, _map.Capacity);
            Array.Resize(ref _settings, _map.Capacity);
            Array.Resize(ref _kinds, _map.Capacity);
            Array.Resize(ref _sizes, _map.Capacity);
        }

        int slot = _map.Count - 1;
        _shapes[slot] = shape;
        _settings[slot] = null;
        _kinds[slot] = kind;
        _sizes[slot] = size;
        return new ShapeHandle(handle);
    }
}
