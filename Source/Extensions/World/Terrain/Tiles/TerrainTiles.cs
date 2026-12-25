using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Shapes;

namespace Straylight.Extensions.Terrain.Tiles;

/// <summary>
/// What a loaded ground shows and collides with: an entity a tile, a child of the ground's, with a mesh, a picture its material
/// blends the layers by, and a static height field paths are found on. They are made anew where the final ground changed, a few
/// tiles a frame, those nearest a place first. A game that draws nothing has the bodies alone.
/// </summary>
internal sealed class TerrainTiles
{
    /// <summary>Tiles made anew in a frame at most.</summary>
    public const int PerFrame = 8;

    private readonly Game _game;
    private readonly GraphicsManager? _graphics;
    private readonly GroundPicture? _colors;
    private readonly EntityMap _tiles = new EntityMap(64);
    private readonly float[] _heights = new float[TileMeshBuilder.Vertices];
    private readonly Vector3[] _positions = Array.Empty<Vector3>();
    private readonly VertexAttributes[] _attributes = Array.Empty<VertexAttributes>();
    private readonly uint[] _indices = Array.Empty<uint>();
    private readonly uint[] _texels = Array.Empty<uint>();
    private readonly MeshPart[] _part = new MeshPart[1];
    private readonly LogCategory _log;
    private readonly Material[] _material = new Material[1];

    // A row a tile.
    private Mesh?[] _meshes = Array.Empty<Mesh?>();
    private Texture?[] _pictures = Array.Empty<Texture?>();
    private ShapeHandle[] _shapes = Array.Empty<ShapeHandle>();
    private int _made;

    public TerrainTiles(Game game)
    {
        _game = game;
        _log = game.Engine.Log.Category("Terrain");
        if (game.Graphics is not null)
        {
            GraphicsManager graphics = game.Engine.Graphics!;
            RenderScene scene = game.Graphics.GetScene(RenderLayers.World);
            _graphics = graphics;
            _colors = new GroundPicture(graphics, scene);
            _positions = new Vector3[TileMeshBuilder.Vertices];
            _attributes = new VertexAttributes[TileMeshBuilder.Vertices];
            _indices = new uint[TileMeshBuilder.MostIndices];
            _texels = new uint[TileMapBuilder.Width * TileMapBuilder.Height];
        }
    }

    /// <summary>The whole ground's colour from above; none in a game that draws nothing.</summary>
    public GroundPicture? Colors
    {
        get
        {
            return _colors;
        }
    }

    public bool IsTile(Entity entity)
    {
        return _tiles.Has(entity);
    }

    public Entity GetEntity(int tile)
    {
        return _tiles.GetEntity(tile);
    }

    /// <summary>An entity for each tile of the ground, showing nothing yet.</summary>
    public void Begin(TerrainGrid grid, Entity ground)
    {
        int count = grid.Flags.Length;
        _meshes = new Mesh?[count];
        _pictures = new Texture?[count];
        _shapes = new ShapeHandle[count];
        _made++;
        LoadMaterial(grid.Head.Material);
        _colors?.Begin(grid);
        EntityId groundId = _game.Names.GetId(ground);
        float side = TerrainGrid.TileCells * grid.Cell;
        for (int tile = 0; tile < count; tile++)
        {
            int tileX = tile % grid.TilesX;
            int tileZ = tile / grid.TilesX;
            Entity entity = _game.Entities.Create();
            Transform place = Transform.Identity;
            place.Position = new Vector3(tileX * side, 0, tileZ * side);
            _game.Transforms.Add(entity, in place, ground);
            EntityId id = groundId.Combine(new EntityId((ulong)tile + 1));
            string x = tileX.ToString("00", CultureInfo.InvariantCulture);
            string z = tileZ.ToString("00", CultureInfo.InvariantCulture);
            _game.Names.Set(entity, id, "tile.x" + x + "z" + z);
            _tiles.Add(entity);
        }
    }

    /// <summary>Destroys every tile's entity and what was made for it.</summary>
    public void End()
    {
        PhysicsManager physics = _game.Physics;
        _colors?.End();
        for (int tile = _tiles.Count - 1; tile >= 0; tile--)
        {
            Entity entity = _tiles.GetEntity(tile);
            if (_game.Graphics is not null)
            {
                _game.Graphics.Meshes.Remove(entity);
            }

            _meshes[tile]?.Dispose();
            _pictures[tile]?.Dispose();
            if (physics.HasBody(entity))
            {
                physics.RemoveBody(entity);
            }

            if (!_shapes[tile].IsNone)
            {
                physics.Shapes.Release(_shapes[tile]);
            }

            if (_game.Entities.IsAlive(entity))
            {
                _game.Entities.Destroy(entity);
            }

            _game.Names.Remove(entity);
            int row;
            int moved;
            _tiles.Remove(entity, out row, out moved);
        }
    }

    /// <summary>
    /// Makes what waits of up to so many tiles, those nearest the place first; tiles whose bodies alone wait are left while bodies
    /// are held.
    /// </summary>
    public void Make(TerrainGrid grid, Vector3 focus, int most, bool holdBodies)
    {
        TileFlags wanted = TileFlags.Made;
        if (holdBodies)
        {
            wanted = TileFlags.Mesh | TileFlags.Picture;
        }

        if (!grid.IsWaiting(wanted))
        {
            return;
        }

        for (int made = 0; made < most; made++)
        {
            int tile = FindNearest(grid, focus, wanted);
            if (tile < 0)
            {
                return;
            }

            TileFlags flags = grid.Flags[tile] & wanted;
            grid.Flags[tile] &= ~wanted;
            if (_graphics is not null)
            {
                if ((flags & (TileFlags.Picture | TileFlags.Mesh)) != 0)
                {
                    _colors!.Write(grid, tile % grid.TilesX, tile / grid.TilesX);
                }

                if ((flags & TileFlags.Picture) != 0)
                {
                    MakePicture(grid, tile);
                }

                if ((flags & TileFlags.Mesh) != 0)
                {
                    MakeMesh(grid, tile);
                }
            }

            if ((flags & TileFlags.Body) != 0)
            {
                MakeBody(grid, tile);
            }
        }
    }

    /// <summary>Shows the ground's colour from above as the tiles made so far have it, so many seconds after the last time.</summary>
    public void ShowColors(TerrainGrid grid, float seconds)
    {
        _colors?.Show(grid, seconds);
    }

    // The ground's material; the extension's own, and told, where it can't be read.
    private void LoadMaterial(string path)
    {
        if (_graphics is null)
        {
            return;
        }

        ResourceManager resources = _game.Engine.Resources;
        Material? material;
        string? problem;
        if (!resources.TryLoad<Material>(path, out material, out problem))
        {
            _log.Write(LogLevel.Warning, "The ground's material " + path + " can't be read (" + problem + "); it is drawn with " + TerrainHead.DefaultMaterial + ".");
            material = resources.Load<Material>(TerrainHead.DefaultMaterial);
        }

        _material[0] = material!;
    }

    private static int FindNearest(TerrainGrid grid, Vector3 focus, TileFlags wanted)
    {
        float side = TerrainGrid.TileCells * grid.Cell;
        float focusX = ((focus.X - grid.Origin.X) / side) - 0.5f;
        float focusZ = ((focus.Z - grid.Origin.Z) / side) - 0.5f;
        int nearest = -1;
        float least = float.MaxValue;
        for (int tile = 0; tile < grid.Flags.Length; tile++)
        {
            if ((grid.Flags[tile] & wanted) == 0)
            {
                continue;
            }

            float x = (tile % grid.TilesX) - focusX;
            float z = (tile / grid.TilesX) - focusZ;
            float apart = (x * x) + (z * z);
            if (apart < least)
            {
                least = apart;
                nearest = tile;
            }
        }

        return nearest;
    }

    private void MakePicture(TerrainGrid grid, int tile)
    {
        TileMapBuilder.Build(grid, tile % grid.TilesX, tile / grid.TilesX, _texels);
        TextureDescription description = new TextureDescription(TileMapBuilder.Width, TileMapBuilder.Height, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead);
        description.Name = "Terrain tile";
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(_texels.AsSpan());
        GpuTexture contents = _graphics!.Device.CreateTexture(in description, bytes);
        Texture? picture = _pictures[tile];
        if (picture is null)
        {
            _pictures[tile] = _graphics.Textures.Add(NameOf(tile), contents);
        }
        else
        {
            _graphics.Textures.Update(picture, contents);
        }
    }

    private void MakeMesh(TerrainGrid grid, int tile)
    {
        Entity entity = _tiles.GetEntity(tile);
        int indices = TileMeshBuilder.Build(grid, tile % grid.TilesX, tile / grid.TilesX, _positions, _attributes, _indices);
        Mesh? mesh = _meshes[tile];
        if (indices == 0)
        {
            if (mesh is not null)
            {
                _game.Graphics!.Meshes.SetVisible(entity, false);
            }

            return;
        }

        _part[0] = new MeshPart(0, indices, 0, _positions.Length);
        _part[0].BaseColor = Vector4.One;
        _part[0].Texture = _pictures[tile]!.Handle;
        MeshData data = new MeshData();
        data.Positions = _positions;
        data.Attributes = _attributes;
        data.Indices = _indices.AsSpan(0, indices);
        data.Parts = _part;
        if (mesh is not null)
        {
            _graphics!.Meshes.Update(mesh, in data);
            _game.Graphics!.Meshes.SetMesh(entity, mesh);
            _game.Graphics.Meshes.SetVisible(entity, true);
            return;
        }

        mesh = _graphics!.Meshes.Add(NameOf(tile), in data);
        _meshes[tile] = mesh;
        _game.Graphics!.Meshes.AddOwned(entity, mesh, _material, MeshFlags.None);
    }

    private void MakeBody(TerrainGrid grid, int tile)
    {
        PhysicsManager physics = _game.Physics;
        Entity entity = _tiles.GetEntity(tile);
        if (physics.HasBody(entity))
        {
            physics.RemoveBody(entity);
        }

        ShapeHandle old = _shapes[tile];
        ShapeHandle shape = ShapeHandle.None;
        if (CopyHeights(grid, tile))
        {
            shape = physics.Shapes.AddHeightField(_heights, TerrainGrid.TileSamples, grid.Cell);
            BodyDescription description = BodyDescription.Of(BodyKindType.Static, shape);
            description.IsOwned = true;
            physics.AddBody(entity, in description);
        }

        _shapes[tile] = shape;
        if (!old.IsNone)
        {
            physics.Shapes.Release(old);
        }
    }

    // The tile's heights, none at a sample whose four cells are all holes, as the body has no ground round such a one; false when
    // there is no cell of ground.
    private bool CopyHeights(TerrainGrid grid, int tile)
    {
        int firstX = tile % grid.TilesX * TerrainGrid.TileCells;
        int firstZ = tile / grid.TilesX * TerrainGrid.TileCells;
        bool any = false;
        for (int row = 0; row < TerrainGrid.TileSamples; row++)
        {
            int z = firstZ + row;
            int sample = (z * grid.SamplesX) + firstX;
            for (int column = 0; column < TerrainGrid.TileSamples; column++)
            {
                float height = grid.Heights[sample + column];
                if (grid.IsInHole(firstX + column, z))
                {
                    height = float.MaxValue;
                }
                else
                {
                    any = true;
                }

                _heights[(row * TerrainGrid.TileSamples) + column] = height;
            }
        }

        return any;
    }

    private string NameOf(int tile)
    {
        return "Terrain/" + _made.ToString(CultureInfo.InvariantCulture) + "/" + tile.ToString(CultureInfo.InvariantCulture);
    }
}
