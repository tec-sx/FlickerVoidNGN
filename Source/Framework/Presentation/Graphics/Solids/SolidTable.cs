using System;
using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Shapes;

namespace Straylight.Framework.Graphics.Solids;

/// <summary>
/// The entities shaped by a solid. Each row makes what the shape needs from the parts below: a mesh in code with the Engine's mesh
/// table and a look of it (when the game draws), and a body of the shape (when it has one), so it is drawn, outlined and cut away as
/// any model is, it collides, and paths go round it. The look and the body are owned: the meshLook and rigidBody kinds leave them to
/// this table, which writes the solid's row alone. <see cref="Set"/> puts another shape in place, as an edit in the editor does; a
/// shape read from a <c>.slsolid</c> follows its file when the file changes. Pattern: data-oriented table.
/// </summary>
public sealed class SolidTable : IDisposable
{
    private readonly EntityMap _map = new EntityMap(64);
    private readonly TransformManager _transforms;
    private readonly PhysicsManager _physics;
    private readonly RenderManager? _graphics;
    private readonly MeshTable? _meshes;
    private readonly ResourceManager _resources;
    private readonly LogCategory _log;
    private readonly SolidTriangles _triangles = new SolidTriangles();
    private readonly Material[] _material = new Material[1];
    private Solid[] _shapes;
    private Vector3[] _boxes;
    private string[] _files;
    private string[] _materials;
    private SolidBodyType[] _bodies;
    private float[] _masses;
    private bool[] _obstacles;
    private bool[] _sharedTextures;
    private TextureBend[]?[] _bends;
    private Mesh?[] _meshRows;
    private ShapeHandle[] _bodyShapes;
    private Solid?[] _bodySolids;
    private int _made;
    private bool _disposed;

    /// <summary>A table for a game that draws when <paramref name="graphics"/> and <paramref name="meshes"/> are given, else one of bodies alone.</summary>
    public SolidTable(TransformManager transforms, ComponentKinds kinds, PhysicsManager physics, RenderManager? graphics, MeshTable? meshes, ResourceManager resources, LogCategory log)
    {
        _transforms = transforms;
        _physics = physics;
        _graphics = graphics;
        _meshes = meshes;
        if (graphics is null)
        {
            _meshes = null;
        }

        _resources = resources;
        _log = log;
        int capacity = _map.Capacity;
        _shapes = new Solid[capacity];
        _boxes = new Vector3[capacity];
        _files = new string[capacity];
        _materials = new string[capacity];
        _bodies = new SolidBodyType[capacity];
        _masses = new float[capacity];
        _obstacles = new bool[capacity];
        _sharedTextures = new bool[capacity];
        _bends = new TextureBend[]?[capacity];
        _meshRows = new Mesh?[capacity];
        _bodyShapes = new ShapeHandle[capacity];
        _bodySolids = new Solid?[capacity];
        SolidLoader loader = new SolidLoader();
        string[] extensions = new string[] { SolidLoader.Extension };
        ResourceType<Solid> type = ResourceType.Binary<Solid>("solid", loader, extensions);
        resources.Register(type);
        resources.Changed += HandleChanged;
        kinds.Register(new SolidKind(this, resources));
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _map.Entities;
        }
    }

    /// <summary>
    /// Shapes the entity, which has a transform, by the description: its look and its body are made at its place. Throws for an
    /// entity with a solid, a look or a body already, and for a body physics refuses.
    /// </summary>
    public void Add(Entity entity, in SolidDescription description)
    {
        if (_map.Has(entity))
        {
            throw new InvalidOperationException("The entity has a solid already.");
        }

        if (!_transforms.Has(entity))
        {
            throw new ArgumentException("A solid's entity has a transform.", nameof(entity));
        }

        if (_graphics is not null && _graphics.Meshes.Has(entity))
        {
            throw new InvalidOperationException("The entity has a look already; a solid is its own look.");
        }

        if (description.Body != SolidBodyType.None && _physics.HasBody(entity))
        {
            throw new InvalidOperationException("The entity has a body already; a solid makes its own.");
        }

        int row = _map.Add(entity);
        if (row == _shapes.Length)
        {
            Grow(_map.Capacity);
        }

        _shapes[row] = description.Shape;
        _boxes[row] = description.Box;
        _files[row] = Text(description.File);
        _materials[row] = Text(description.Material);
        _bodies[row] = description.Body;
        _masses[row] = description.Mass;
        _obstacles[row] = description.IsObstacle;
        _sharedTextures[row] = description.SharesTexture;
        _bends[row] = description.Bends;
        _meshRows[row] = null;
        _bodyShapes[row] = ShapeHandle.None;
        _bodySolids[row] = description.BodyShape;
        _triangles.Write(description.Shape, description.SharesTexture, description.Bends);
        try
        {
            AddLook(entity, row);
            AddBody(entity, row);
        }
        catch
        {
            if (_graphics is not null)
            {
                _graphics.Meshes.Remove(entity);
            }

            Forget(entity);
            throw;
        }
    }

    /// <summary>
    /// Puts another shape in place of the entity's: its mesh is written anew behind the same handle and its body is made again at its
    /// place (the joints on it go with the old one). It keeps its material and body, and is written as points and faces from now on.
    /// </summary>
    public void Set(Entity entity, Solid shape)
    {
        int row = RowOf(entity);
        _boxes[row] = Vector3.Zero;
        _files[row] = string.Empty;
        Replace(entity, row, shape);
    }

    public bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    public Solid Get(Entity entity)
    {
        return _shapes[RowOf(entity)];
    }

    /// <summary>What the row is made with now.</summary>
    public SolidDescription GetDescription(Entity entity)
    {
        int row = RowOf(entity);
        SolidDescription description = new SolidDescription();
        description.Shape = _shapes[row];
        description.Box = _boxes[row];
        description.File = _files[row];
        description.Material = _materials[row];
        description.Body = _bodies[row];
        description.Mass = _masses[row];
        description.IsObstacle = _obstacles[row];
        description.SharesTexture = _sharedTextures[row];
        description.Bends = _bends[row];
        description.BodyShape = _bodySolids[row];
        return description;
    }

    /// <summary>The mesh made for it; null in a game that does not draw.</summary>
    public Mesh? GetMesh(Entity entity)
    {
        return _meshRows[RowOf(entity)];
    }

    /// <summary>Takes the solid away, with its look and its body; an entity without one is skipped.</summary>
    public void Remove(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        if (_graphics is not null)
        {
            _graphics.Meshes.Remove(entity);
        }

        if (_bodies[row] != SolidBodyType.None)
        {
            _physics.RemoveBody(entity);
        }

        Forget(entity);
    }

    /// <summary>Forgets the destroyed, taking their bodies away before their shapes go; graphics has taken their looks away itself.</summary>
    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Entity entity = destroyed[i];
            int row = _map.GetRow(entity);
            if (row < 0)
            {
                continue;
            }

            if (_bodies[row] != SolidBodyType.None)
            {
                _physics.RemoveBody(entity);
            }

            Forget(entity);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _resources.Changed -= HandleChanged;
        while (_map.Count > 0)
        {
            ReadOnlySpan<Entity> entities = _map.Entities;
            Forget(entities[entities.Length - 1]);
        }
    }

    private void Replace(Entity entity, int row, Solid shape)
    {
        _shapes[row] = shape;
        _bodySolids[row] = null;
        _triangles.Write(shape, _sharedTextures[row], _bends[row]);
        Mesh? mesh = _meshRows[row];
        if (mesh is not null)
        {
            MeshData data = _triangles.ToMeshData();
            _meshes!.Update(mesh, in data);
            _graphics!.Meshes.SetMesh(entity, mesh);
        }

        if (_bodies[row] != SolidBodyType.None)
        {
            _physics.RemoveBody(entity);
            ReleaseShape(row);
            AddBody(entity, row);
        }
    }

    // The triangles written last are this row's.
    private void AddLook(Entity entity, int row)
    {
        if (_graphics is null || _meshes is null)
        {
            return;
        }

        _made++;
        string name = "Solid/" + _made;
        MeshData data = _triangles.ToMeshData();
        Mesh mesh = _meshes.Add(name, in data);
        _meshRows[row] = mesh;
        ReadOnlySpan<Material> materials = ReadOnlySpan<Material>.Empty;
        string path = _materials[row];
        if (path.Length > 0)
        {
            Material? material;
            string? problem;
            if (_resources.TryLoad<Material>(path, out material, out problem))
            {
                _material[0] = material!;
                materials = _material;
            }
            else if (_log.IsOn(LogLevel.Warning))
            {
                _log.Write(LogLevel.Warning, "A solid's material " + path + " can't be read (" + problem + "); it draws with the default.");
            }
        }

        // Such a texture runs on over solids side by side and along round walls, so what is painted on them lies by it.
        MeshFlags flags = _sharedTextures[row] ? MeshFlags.MetricUv : MeshFlags.None;
        _graphics.Meshes.AddOwned(entity, mesh, materials, flags);
        _material[0] = null!;
    }

    // The triangles written last are this row's.
    private void AddBody(Entity entity, int row)
    {
        SolidBodyType body = _bodies[row];
        if (body == SolidBodyType.None)
        {
            return;
        }

        Solid solid = _shapes[row];
        if (_bodySolids[row] is not null)
        {
            solid = _bodySolids[row]!;
            _triangles.Write(solid);
        }

        ReadOnlySpan<Vector3> points = solid.Points;
        ShapeHandle shape;
        BodyKindType kind;
        if (body == SolidBodyType.Dynamic)
        {
            shape = _physics.Shapes.AddHull(points);
            kind = BodyKindType.Dynamic;
        }
        else
        {
            ReadOnlySpan<int> indices = new ReadOnlySpan<int>(_triangles.BodyIndices, 0, _triangles.BodyIndexCount);
            if (solid.IsClosed)
            {
                shape = _physics.Shapes.AddClosedTriangles(points, indices);
            }
            else
            {
                // A shape with a hole, as the editor's mesh tools leave it for a moment, has no inside for paths to keep out of.
                shape = _physics.Shapes.AddTriangles(points, indices);
            }
            kind = BodyKindType.Static;
            if (body == SolidBodyType.Kinematic)
            {
                kind = BodyKindType.Kinematic;
            }
        }

        _bodyShapes[row] = shape;
        BodyDescription description = BodyDescription.Of(kind, shape);
        description.Mass = _masses[row];
        description.IsObstacle = _obstacles[row];
        description.IsOwned = true;
        _physics.AddBody(entity, in description);
    }

    // The row leaves the table with its mesh and its shape; the look and the body are the caller's to take away first.
    private void Forget(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        Mesh? mesh = _meshRows[row];
        if (mesh is not null)
        {
            mesh.Dispose();
        }

        ReleaseShape(row);
        int moved;
        _map.Remove(entity, out row, out moved);
        if (row != moved)
        {
            _shapes[row] = _shapes[moved];
            _boxes[row] = _boxes[moved];
            _files[row] = _files[moved];
            _materials[row] = _materials[moved];
            _bodies[row] = _bodies[moved];
            _masses[row] = _masses[moved];
            _obstacles[row] = _obstacles[moved];
            _sharedTextures[row] = _sharedTextures[moved];
            _bends[row] = _bends[moved];
            _meshRows[row] = _meshRows[moved];
            _bodyShapes[row] = _bodyShapes[moved];
            _bodySolids[row] = _bodySolids[moved];
        }

        _shapes[moved] = null!;
        _files[moved] = null!;
        _materials[moved] = null!;
        _meshRows[moved] = null;
        _bodyShapes[moved] = ShapeHandle.None;
        _bodySolids[moved] = null;
        _bends[moved] = null;
    }

    private void ReleaseShape(int row)
    {
        ShapeHandle shape = _bodyShapes[row];
        if (!shape.IsNone)
        {
            _physics.Shapes.Release(shape);
            _bodyShapes[row] = ShapeHandle.None;
        }
    }

    // A .slsolid written anew reshapes every solid read from it; one that can no longer be read keeps the shape it had.
    private void HandleChanged(string path)
    {
        if (!path.EndsWith(SolidLoader.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        for (int row = 0; row < _map.Count; row++)
        {
            if (!ResourcePath.Comparer.Equals(_files[row], path))
            {
                continue;
            }

            Solid? shape;
            string? problem;
            if (!_resources.TryLoad<Solid>(path, out shape, out problem))
            {
                if (_log.IsOn(LogLevel.Warning))
                {
                    _log.Write(LogLevel.Warning, path + " can't be read (" + problem + "); its solids keep their shape.");
                }

                return;
            }

            Entity entity = _map.GetEntity(row);
            Replace(entity, row, shape!);
        }
    }

    private int RowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity has no solid.", nameof(entity));
        }

        return row;
    }

    private static string Text(string? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        return value;
    }

    private void Grow(int capacity)
    {
        Array.Resize(ref _shapes, capacity);
        Array.Resize(ref _boxes, capacity);
        Array.Resize(ref _files, capacity);
        Array.Resize(ref _materials, capacity);
        Array.Resize(ref _bodies, capacity);
        Array.Resize(ref _masses, capacity);
        Array.Resize(ref _obstacles, capacity);
        Array.Resize(ref _sharedTextures, capacity);
        Array.Resize(ref _bends, capacity);
        Array.Resize(ref _meshRows, capacity);
        Array.Resize(ref _bodyShapes, capacity);
        Array.Resize(ref _bodySolids, capacity);
    }
}
