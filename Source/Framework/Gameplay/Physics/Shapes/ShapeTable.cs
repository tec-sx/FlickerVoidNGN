using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Jolt = JoltPhysicsSharp;

namespace Straylight.Framework.Physics.Shapes;

/// <summary>
/// The collision shapes, shared between bodies: a hundred crates of one size are one shape. A released shape goes with
/// the last body made with it, at once when there is none. Each shape also keeps its bounds and the triangles
/// that stand for it when the ground is built for paths: a box its faces, a sphere and a capsule an eight-sided column round them,
/// a hull the box round its points, triangles, height fields and compounds their own.
/// </summary>
public sealed class ShapeTable : IDisposable
{
    /// <summary>The thinnest a shape is, in metres.</summary>
    public const float LeastSize = 0.001f;

    /// <summary>The farthest a shape reaches from its middle, in metres.</summary>
    public const float MostSize = 10000;

    private const float ConvexRadius = 0.05f;
    private const int ColumnSides = 8;

    // Two samples share a block: the finest the field's own tree goes, and the least a hole in it takes away.
    private const int HeightFieldBlock = 2;
    private static readonly Bounds Everywhere = new Bounds(new Vector3(-4 * MostSize), new Vector3(4 * MostSize));

    // An eight-sided column round a circle: its corners lie this far out for its sides to touch the circle.
    private static readonly float ColumnReach = 1 / MathF.Cos(MathF.PI / ColumnSides);

    private readonly HandleMap _map;
    private Jolt.Shape?[] _shapes;
    private Jolt.BodyCreationSettings?[] _settings;
    private ShapeKindType[] _kinds;
    private Vector3[] _sizes;
    private Bounds[] _bounds;
    private Vector3[]?[] _points;
    private int[]?[] _indices;
    private int[]?[] _solids;
    private float[]?[] _heights;
    private int[] _holders;
    private bool[] _released;
    private Jolt.IndexedTriangle[] _triangles = new Jolt.IndexedTriangle[64];
    private Vector3[] _sparePoints = Array.Empty<Vector3>();
    private int[] _spareIndices = Array.Empty<int>();
    private float[] _spareHeights = Array.Empty<float>();

    internal ShapeTable()
    {
        _map = new HandleMap(64);
        _shapes = new Jolt.Shape?[_map.Capacity];
        _settings = new Jolt.BodyCreationSettings?[_map.Capacity];
        _kinds = new ShapeKindType[_map.Capacity];
        _sizes = new Vector3[_map.Capacity];
        _bounds = new Bounds[_map.Capacity];
        _points = new Vector3[]?[_map.Capacity];
        _indices = new int[]?[_map.Capacity];
        _solids = new int[]?[_map.Capacity];
        _heights = new float[]?[_map.Capacity];
        _holders = new int[_map.Capacity];
        _released = new bool[_map.Capacity];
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
        float largest = MathF.Max(halfSize.X, MathF.Max(halfSize.Y, halfSize.Z));
        if (!IsSize(smallest) || !IsSize(largest))
        {
            throw new ArgumentOutOfRangeException(nameof(halfSize), "A box's half sizes are 1 mm to 10 km.");
        }

        float radius = MathF.Min(ConvexRadius, smallest);
        Jolt.BoxShape shape = new Jolt.BoxShape(halfSize, radius);
        return Keep(shape, ShapeKindType.Box, halfSize, new Bounds(-halfSize, halfSize), null, null);
    }

    public ShapeHandle AddSphere(float radius)
    {
        if (!IsSize(radius))
        {
            throw new ArgumentOutOfRangeException(nameof(radius), "A sphere's radius is 1 mm to 10 km.");
        }

        Jolt.SphereShape shape = new Jolt.SphereShape(radius);
        Vector3 reach = new Vector3(radius);
        return Keep(shape, ShapeKindType.Sphere, new Vector3(radius, 0, 0), new Bounds(-reach, reach), null, null);
    }

    /// <summary>An upright capsule <paramref name="height"/> tall from end to end, about the body's place; one no taller than its width is a sphere.</summary>
    public ShapeHandle AddCapsule(float radius, float height)
    {
        if (!IsSize(radius) || !(height <= MostSize))
        {
            throw new ArgumentOutOfRangeException(nameof(radius), "A capsule's radius is 1 mm to 10 km and its height no more.");
        }

        float halfCylinder = height * 0.5f - radius;
        if (halfCylinder <= 0)
        {
            Jolt.SphereShape sphere = new Jolt.SphereShape(radius);
            Vector3 ball = new Vector3(radius);
            return Keep(sphere, ShapeKindType.Sphere, new Vector3(radius, 0, 0), new Bounds(-ball, ball), null, null);
        }

        Jolt.CapsuleShape shape = new Jolt.CapsuleShape(halfCylinder, radius);
        Vector3 reach = new Vector3(radius, height * 0.5f, radius);
        return Keep(shape, ShapeKindType.Capsule, new Vector3(radius, height, 0), new Bounds(-reach, reach), null, null);
    }

    /// <summary>The smallest convex shape holding the points.</summary>
    public ShapeHandle AddHull(ReadOnlySpan<Vector3> points)
    {
        if (points.Length < 4)
        {
            throw new ArgumentException("A hull needs at least four points.", nameof(points));
        }

        Bounds bounds = BoundsOf(points);

        Jolt.ConvexHullShapeSettings settings = new Jolt.ConvexHullShapeSettings(points, ConvexRadius);
        try
        {
            Jolt.Shape shape = settings.Create();
            return Keep(shape, ShapeKindType.Hull, Vector3.Zero, bounds, null, null);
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

        Bounds bounds = BoundsOf(points);
        int count = indices.Length / 3;
        if (_triangles.Length < count)
        {
            _triangles = new Jolt.IndexedTriangle[count * 2];
        }

        for (int t = 0; t < count; t++)
        {
            int a = indices[t * 3];
            int b = indices[t * 3 + 1];
            int c = indices[t * 3 + 2];
            if ((uint)a >= (uint)points.Length || (uint)b >= (uint)points.Length || (uint)c >= (uint)points.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(indices), "An index names no point.");
            }

            _triangles[t] = new Jolt.IndexedTriangle(in a, in b, in c, 0, 0);
        }

        Vector3[] keptPoints = Copy(points, ref _sparePoints);
        Span<Jolt.IndexedTriangle> triangles = new Span<Jolt.IndexedTriangle>(_triangles, 0, count);
        Jolt.MeshShapeSettings settings = new Jolt.MeshShapeSettings(keptPoints, triangles);
        try
        {
            Jolt.Shape shape = settings.Create();
            int[] keptIndices = Copy(indices, ref _spareIndices);
            return Keep(shape, ShapeKindType.Triangles, Vector3.Zero, bounds, keptPoints, keptIndices);
        }
        finally
        {
            settings.Dispose();
        }
    }

    /// <summary>
    /// Triangles of one closed shape wound counter-clockwise seen from outside, such as a solid's, for static and kinematic bodies:
    /// as <see cref="AddTriangles"/>, but when the ground is built what lies within them is not ground.
    /// </summary>
    public ShapeHandle AddClosedTriangles(ReadOnlySpan<Vector3> points, ReadOnlySpan<int> indices)
    {
        ShapeHandle shape = AddTriangles(points, indices);
        int[] solids = new int[] { 0, indices.Length / 3 };
        _solids[SlotOf(shape)] = solids;
        return shape;
    }

    /// <summary>
    /// Ground that never moves, from <paramref name="side"/> heights a side (3 to 1,025) in metres, row by row along z from the body's
    /// place and <paramref name="cell"/> metres apart: only static and kinematic bodies take it. A height of float.MaxValue is no
    /// ground there, nor in the four squares round it. A square is two triangles, split from its first corner to its last.
    /// </summary>
    public ShapeHandle AddHeightField(ReadOnlySpan<float> heights, int side, float cell)
    {
        if (side < 3 || side > 1025 || heights.Length != side * side)
        {
            throw new ArgumentException("A height field has 3 to 1,025 samples a side and a height for each.", nameof(heights));
        }

        if (!IsSize(cell) || !IsSize(cell * (side - 1)))
        {
            throw new ArgumentOutOfRangeException(nameof(cell), "A height field's samples are 1 mm or more apart and it is no wider than 10 km.");
        }

        float lowest = float.MaxValue;
        float highest = float.MinValue;
        for (int i = 0; i < heights.Length; i++)
        {
            float height = heights[i];
            if (height == float.MaxValue)
            {
                continue;
            }

            if (!(MathF.Abs(height) <= MostSize))
            {
                throw new ArgumentOutOfRangeException(nameof(heights), "A height is within 10 km of the body's place.");
            }

            lowest = MathF.Min(lowest, height);
            highest = MathF.Max(highest, height);
        }

        if (lowest > highest)
        {
            throw new ArgumentException("A height field has ground somewhere.", nameof(heights));
        }

        float[] kept = Copy(heights, ref _spareHeights);
        Vector3 offset = Vector3.Zero;
        Vector3 scale = new Vector3(cell, 1, cell);
        Jolt.HeightFieldShapeSettings settings = new Jolt.HeightFieldShapeSettings(kept, in offset, in scale, (uint)side);
        try
        {
            settings.BlockSize = HeightFieldBlock;
            Jolt.Shape shape = settings.Create();
            float reach = cell * (side - 1);
            Bounds bounds = new Bounds(new Vector3(0, lowest, 0), new Vector3(reach, highest, reach));
            ShapeHandle handle = Keep(shape, ShapeKindType.HeightField, new Vector3(cell, side, 0), bounds, null, null);
            _heights[SlotOf(handle)] = kept;
            return handle;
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
            TriangleList parts = new TriangleList();
            for (int i = 0; i < shapes.Length; i++)
            {
                Matrix4x4 place = Matrix4x4.CreateFromQuaternion(places[i].Rotation);
                place.Translation = places[i].Position;
                WriteTriangles(shapes[i], in place, in Everywhere, parts);
            }

            Vector3[] points = new Vector3[parts.PointCount];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = parts.GetPoint(i);
            }

            int[] kept = parts.Indices.AsSpan(0, parts.IndexCount).ToArray();
            int[] solids = parts.Solids.AsSpan(0, parts.SolidCount * 2).ToArray();
            ShapeHandle handle = Keep(shape, ShapeKindType.Compound, Vector3.Zero, BoundsOf(points), points, kept);
            _solids[SlotOf(handle)] = solids;
            return handle;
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

    /// <summary>A box's half sizes; a sphere's radius in X; a capsule's radius in X and height in Y; a height field's cell in X and samples a side in Y; nothing for the rest.</summary>
    public Vector3 GetSize(ShapeHandle shape)
    {
        return _sizes[SlotOf(shape)];
    }

    /// <summary>The box round the shape about the body's place.</summary>
    public Bounds GetBounds(ShapeHandle shape)
    {
        return _bounds[SlotOf(shape)];
    }

    /// <summary>The middle of the shape's mass about the body's place.</summary>
    public Vector3 GetCenterOfMass(ShapeHandle shape)
    {
        return Get(shape).CenterOfMass;
    }

    /// <summary>
    /// Adds the triangles that stand for the shape when the ground is built, placed by <paramref name="world"/>: a box's faces, an
    /// eight-sided column round a sphere or a capsule, the box round a hull's points, a mesh's or a compound's own triangles, and of a
    /// height field the squares whose boxes meet the <paramref name="area"/>, in the world's space.
    /// </summary>
    public void WriteTriangles(ShapeHandle shape, in Matrix4x4 world, in Bounds area, TriangleList into)
    {
        int slot = SlotOf(shape);
        Bounds bounds = _bounds[slot];
        int first = into.TriangleCount;
        switch (_kinds[slot])
        {
            case ShapeKindType.Box:
            case ShapeKindType.Hull:
                WriteBox(bounds, in world, into);
                into.AddSolid(first, into.TriangleCount - first);
                break;
            case ShapeKindType.Sphere:
            case ShapeKindType.Capsule:
                WriteColumn(bounds.Max.X, bounds.Min.Y, bounds.Max.Y, in world, into);
                into.AddSolid(first, into.TriangleCount - first);
                break;
            case ShapeKindType.HeightField:
                WriteHeights(_heights[slot]!, _sizes[slot], bounds, in world, in area, into);
                break;
            default:
                WriteMesh(_points[slot]!, _indices[slot]!, in world, into);
                int[]? solids = _solids[slot];
                if (solids is not null)
                {
                    for (int i = 0; i < solids.Length; i += 2)
                    {
                        into.AddSolid(first + solids[i], solids[i + 1]);
                    }
                }

                break;
        }
    }

    /// <summary>The maker is done with the shape: it goes now, or with the last body made with it.</summary>
    public void Release(ShapeHandle shape)
    {
        int slot = _map.GetSlot(shape.Value);
        if (slot < 0)
        {
            return;
        }

        _released[slot] = true;
        if (_holders[slot] == 0)
        {
            Free(shape, slot);
        }
    }

    /// <summary>Keeps the shape although its maker released it, as each body made with it does, until <see cref="Drop"/>: for a body taken away for a while.</summary>
    public void Hold(ShapeHandle shape)
    {
        _holders[SlotOf(shape)]++;
    }

    /// <summary>Gives up one <see cref="Hold"/>.</summary>
    public void Drop(ShapeHandle shape)
    {
        int slot = SlotOf(shape);
        _holders[slot]--;
        if (_released[slot] && _holders[slot] == 0)
        {
            Free(shape, slot);
        }
    }

    private void Free(ShapeHandle shape, int slot)
    {
        Jolt.Shape? kept = _shapes[slot];
        Jolt.BodyCreationSettings? settings = _settings[slot];
        if (_kinds[slot] == ShapeKindType.Triangles)
        {
            _sparePoints = _points[slot]!;
            _spareIndices = _indices[slot]!;
        }
        else if (_kinds[slot] == ShapeKindType.HeightField)
        {
            _spareHeights = _heights[slot]!;
        }

        int gap;
        int moved;
        _map.Remove(shape.Value, out gap, out moved);
        _shapes[gap] = _shapes[moved];
        _settings[gap] = _settings[moved];
        _kinds[gap] = _kinds[moved];
        _sizes[gap] = _sizes[moved];
        _bounds[gap] = _bounds[moved];
        _points[gap] = _points[moved];
        _indices[gap] = _indices[moved];
        _solids[gap] = _solids[moved];
        _heights[gap] = _heights[moved];
        _holders[gap] = _holders[moved];
        _released[gap] = _released[moved];
        _shapes[moved] = null;
        _settings[moved] = null;
        _points[moved] = null;
        _indices[moved] = null;
        _solids[moved] = null;
        _heights[moved] = null;
        settings?.Dispose();
        kept?.Dispose();
    }

    public void Dispose()
    {
        for (int slot = 0; slot < _map.Count; slot++)
        {
            _settings[slot]?.Dispose();
            _shapes[slot]?.Dispose();
        }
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

    // The numbers in an array of their own: the last released shape's when it had as many, as a solid's have while it is edited.
    private static T[] Copy<T>(ReadOnlySpan<T> from, ref T[] spare)
    {
        T[] into = spare;
        if (into.Length != from.Length)
        {
            return from.ToArray();
        }

        spare = Array.Empty<T>();
        from.CopyTo(into);
        return into;
    }

    private ShapeHandle Keep(Jolt.Shape shape, ShapeKindType kind, Vector3 size, Bounds bounds, Vector3[]? points, int[]? indices)
    {
        Handle handle = _map.Add();
        if (_shapes.Length < _map.Capacity)
        {
            Array.Resize(ref _shapes, _map.Capacity);
            Array.Resize(ref _settings, _map.Capacity);
            Array.Resize(ref _kinds, _map.Capacity);
            Array.Resize(ref _sizes, _map.Capacity);
            Array.Resize(ref _bounds, _map.Capacity);
            Array.Resize(ref _points, _map.Capacity);
            Array.Resize(ref _indices, _map.Capacity);
            Array.Resize(ref _solids, _map.Capacity);
            Array.Resize(ref _heights, _map.Capacity);
            Array.Resize(ref _holders, _map.Capacity);
            Array.Resize(ref _released, _map.Capacity);
        }

        int slot = _map.Count - 1;
        _shapes[slot] = shape;
        _settings[slot] = null;
        _kinds[slot] = kind;
        _sizes[slot] = size;
        _bounds[slot] = bounds;
        _points[slot] = points;
        _indices[slot] = indices;
        _solids[slot] = null;
        _heights[slot] = null;
        _holders[slot] = 0;
        _released[slot] = false;
        return new ShapeHandle(handle);
    }

    private static bool IsSize(float size)
    {
        return size >= LeastSize && size <= MostSize;
    }

    private static Bounds BoundsOf(ReadOnlySpan<Vector3> points)
    {
        Vector3 min = new Vector3(float.MaxValue);
        Vector3 max = new Vector3(float.MinValue);
        for (int i = 0; i < points.Length; i++)
        {
            min = Vector3.Min(min, points[i]);
            max = Vector3.Max(max, points[i]);
        }

        // A point that is no number makes a corner that is none, which no comparison holds for.
        Vector3 reach = Vector3.Max(Vector3.Abs(min), Vector3.Abs(max));
        if (!(reach.X <= MostSize && reach.Y <= MostSize && reach.Z <= MostSize))
        {
            throw new ArgumentOutOfRangeException(nameof(points), "A shape's points are within 10 km of its middle.");
        }

        return new Bounds(min, max);
    }

    // Corner i has +x when bit 0 is set, +y with bit 1, +z with bit 2; each face goes round counter-clockwise seen from outside.
    private static void WriteBox(in Bounds box, in Matrix4x4 world, TriangleList into)
    {
        int first = into.PointCount;
        for (int corner = 0; corner < 8; corner++)
        {
            float x = box.Min.X;
            float y = box.Min.Y;
            float z = box.Min.Z;
            if ((corner & 1) != 0)
            {
                x = box.Max.X;
            }

            if ((corner & 2) != 0)
            {
                y = box.Max.Y;
            }

            if ((corner & 4) != 0)
            {
                z = box.Max.Z;
            }

            Vector3 placed = Vector3.Transform(new Vector3(x, y, z), world);
            into.AddPoint(placed);
        }

        AddQuad(into, first, 2, 6, 7, 3);
        AddQuad(into, first, 0, 1, 5, 4);
        AddQuad(into, first, 1, 3, 7, 5);
        AddQuad(into, first, 0, 4, 6, 2);
        AddQuad(into, first, 4, 5, 7, 6);
        AddQuad(into, first, 0, 2, 3, 1);
    }

    private static void AddQuad(TriangleList into, int first, int a, int b, int c, int d)
    {
        into.AddTriangle(first + a, first + b, first + c);
        into.AddTriangle(first + a, first + c, first + d);
    }

    // Points 0 and 1 are the bottom's and the top's middles; then the bottom ring, then the top ring.
    private static void WriteColumn(float radius, float bottom, float top, in Matrix4x4 world, TriangleList into)
    {
        int first = into.PointCount;
        float reach = radius * ColumnReach;
        Vector3 low = Vector3.Transform(new Vector3(0, bottom, 0), world);
        Vector3 high = Vector3.Transform(new Vector3(0, top, 0), world);
        into.AddPoint(low);
        into.AddPoint(high);
        for (int ring = 0; ring < 2; ring++)
        {
            float y = bottom;
            if (ring == 1)
            {
                y = top;
            }

            for (int side = 0; side < ColumnSides; side++)
            {
                float angle = side * MathF.Tau / ColumnSides;
                Vector3 local = new Vector3(MathF.Cos(angle) * reach, y, MathF.Sin(angle) * reach);
                Vector3 placed = Vector3.Transform(local, world);
                into.AddPoint(placed);
            }
        }

        int bottomRing = first + 2;
        int topRing = bottomRing + ColumnSides;
        for (int side = 0; side < ColumnSides; side++)
        {
            int next = (side + 1) % ColumnSides;
            into.AddTriangle(first, bottomRing + side, bottomRing + next);
            into.AddTriangle(first + 1, topRing + next, topRing + side);
            into.AddTriangle(bottomRing + side, topRing + side, topRing + next);
            into.AddTriangle(bottomRing + side, topRing + next, bottomRing + next);
        }
    }

    private static void WriteMesh(Vector3[] points, int[] indices, in Matrix4x4 world, TriangleList into)
    {
        int first = into.PointCount;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 placed = Vector3.Transform(points[i], world);
            into.AddPoint(placed);
        }

        for (int i = 0; i < indices.Length; i += 3)
        {
            into.AddTriangle(first + indices[i], first + indices[i + 1], first + indices[i + 2]);
        }
    }

    // The points of the squares under the area, then two triangles for each square with ground at its corners and its box in the area.
    private static void WriteHeights(float[] heights, Vector3 size, in Bounds bounds, in Matrix4x4 world, in Bounds area, TriangleList into)
    {
        // Held to the shape's own box first, as an area may reach up and down without an end.
        Bounds box = bounds.Transform(in world);
        Vector3 min = Vector3.Max(area.Min, box.Min);
        Vector3 max = Vector3.Min(area.Max, box.Max);
        Bounds held = new Bounds(min, max);
        Matrix4x4 toLocal;
        Matrix4x4.Invert(world, out toLocal);
        Bounds local = held.Transform(in toLocal);
        if (!local.Intersects(in bounds))
        {
            return;
        }

        float cell = size.X;
        int side = (int)size.Y;
        int squares = side - 1;
        int firstX = Math.Clamp((int)MathF.Floor(local.Min.X / cell), 0, squares - 1);
        int lastX = Math.Clamp((int)MathF.Floor(local.Max.X / cell), 0, squares - 1);
        int firstZ = Math.Clamp((int)MathF.Floor(local.Min.Z / cell), 0, squares - 1);
        int lastZ = Math.Clamp((int)MathF.Floor(local.Max.Z / cell), 0, squares - 1);
        int first = into.PointCount;
        for (int z = firstZ; z <= lastZ + 1; z++)
        {
            for (int x = firstX; x <= lastX + 1; x++)
            {
                // No triangle takes a point without ground, but whoever measures the points must not meet its height.
                float height = heights[z * side + x];
                if (height == float.MaxValue)
                {
                    height = bounds.Min.Y;
                }

                Vector3 point = Vector3.Transform(new Vector3(x * cell, height, z * cell), world);
                into.AddPoint(point);
            }
        }

        int row = lastX - firstX + 2;
        for (int z = firstZ; z <= lastZ; z++)
        {
            for (int x = firstX; x <= lastX; x++)
            {
                float a = heights[z * side + x];
                float b = heights[z * side + x + 1];
                float c = heights[(z + 1) * side + x];
                float d = heights[(z + 1) * side + x + 1];
                float low = MathF.Min(MathF.Min(a, b), MathF.Min(c, d));
                float high = MathF.Max(MathF.Max(a, b), MathF.Max(c, d));
                if (high == float.MaxValue || low > local.Max.Y || high < local.Min.Y)
                {
                    continue;
                }

                int at = first + (z - firstZ) * row + x - firstX;
                into.AddTriangle(at, at + row, at + row + 1);
                into.AddTriangle(at, at + row + 1, at + 1);
            }
        }
    }
}
