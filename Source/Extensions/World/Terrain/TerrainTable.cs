using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Extensions.Terrain.Modifiers;
using Straylight.Extensions.Terrain.Tiles;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Terrain;

/// <summary>
/// The ground of the loaded scene, one at most: what it is made of, where it changed, and its base data to sculpt and paint. The
/// questions about the final ground may be asked from any thread as long as the ground is loaded (<see cref="Generation"/>);
/// everything else is the main thread's.
/// </summary>
public sealed class TerrainTable
{
    private readonly Game _game;
    private readonly LogCategory _log;
    private readonly List<Bounds> _changes = new List<Bounds>();
    private readonly List<Bounds> _nextChanges = new List<Bounds>();
    private readonly float[] _heights = new float[TerrainGrid.TileSamples * TerrainGrid.TileSamples];
    private readonly uint[] _control = new uint[TerrainGrid.TileSamples * TerrainGrid.TileSamples];
    private readonly byte[] _cells = new byte[TerrainGrid.TileCells * TerrainGrid.TileCells];
    private readonly TerrainTiles _tiles;
    private readonly TerrainModifiers _modifiers;
    private readonly ModifierRaster _raster = new ModifierRaster();
    private TerrainGrid? _grid;
    private Entity _ground = Entity.None;
    private string _path = string.Empty;
    private int _generation;
    private bool _headChanged;
    private bool _turnTold;
    private bool _isFresh;

    internal TerrainTable(Game game, TerrainModifiers modifiers)
    {
        _game = game;
        _modifiers = modifiers;
        _log = game.Engine.Log.Category("Terrain");
        _tiles = new TerrainTiles(game);
        game.Engine.Resources.Changed += FollowFile;
    }

    /// <summary>False until a scene with a <c>terrain</c> row is loaded.</summary>
    public bool HasGround
    {
        get
        {
            return _grid is not null;
        }
    }

    /// <summary>The entity with the <c>terrain</c> row; none without a ground.</summary>
    public Entity Ground
    {
        get
        {
            return _ground;
        }
    }

    /// <summary>The ground's file; empty for one made in memory.</summary>
    public string Path
    {
        get
        {
            return _path;
        }
    }

    /// <summary>Counts the grounds loaded and unloaded, so whoever works on one over frames sees that it went.</summary>
    public int Generation
    {
        get
        {
            return _generation;
        }
    }

    /// <summary>Whether everything the ground shows and collides with is made as its final ground stands.</summary>
    public bool IsSettled
    {
        get
        {
            return _grid is null || (!_modifiers.IsWaiting && !_grid.IsWaiting(TileFlags.Waiting));
        }
    }

    /// <summary>
    /// While true the bodies of changed tiles wait, as during a stroke of a brush, so paths are found anew once, when it is over.
    /// </summary>
    public bool HoldsBodies { get; set; }

    /// <summary>The place whose tiles are made anew first, such as where a brush is.</summary>
    public Vector3 Focus { get; set; }

    /// <summary>The final ground's box in the world; empty without a ground.</summary>
    public Bounds Box
    {
        get
        {
            if (_grid is null)
            {
                return Bounds.Empty;
            }

            return _grid.Box;
        }
    }

    /// <summary>Metres between two samples; 0 without a ground.</summary>
    public float Cell
    {
        get
        {
            if (_grid is null)
            {
                return 0;
            }

            return _grid.Cell;
        }
    }

    public ReadOnlySpan<string> LayerNames
    {
        get
        {
            if (_grid is null)
            {
                return ReadOnlySpan<string>.Empty;
            }

            return _grid.Head.LayerNames;
        }
    }

    public ReadOnlySpan<TerrainLayer> Layers
    {
        get
        {
            if (_grid is null)
            {
                return ReadOnlySpan<TerrainLayer>.Empty;
            }

            return _grid.Head.Layers;
        }
    }

    /// <summary>
    /// World boxes where the final ground changed since the last frame (its heights, holes or layers, or a ground loaded or unloaded);
    /// they stand from the terrain's place in <see cref="FramePhaseType.Logic"/> (order -10) to the next frame's.
    /// </summary>
    public ReadOnlySpan<Bounds> Changes
    {
        get
        {
            return CollectionsMarshal.AsSpan(_changes);
        }
    }

    /// <summary>The final ground's height at a place of the world; false outside the ground and in a hole.</summary>
    public bool TryGetHeight(float x, float z, out float height)
    {
        TerrainGrid? grid = _grid;
        if (grid is null)
        {
            height = 0;
            return false;
        }

        return grid.TryGetHeight(x, z, out height);
    }

    /// <summary>The final ground's normal, blended from its samples' as it is lit; false outside the ground and in a hole.</summary>
    public bool TryGetNormal(float x, float z, out Vector3 normal)
    {
        TerrainGrid? grid = _grid;
        if (grid is null)
        {
            normal = Vector3.UnitY;
            return false;
        }

        return grid.TryGetNormal(x, z, out normal);
    }

    /// <summary>Heights on a grid of points, <paramref name="step"/> metres apart, row by row from the first; NaN where there is no ground.</summary>
    public void GetHeights(float originX, float originZ, float step, int width, int depth, Span<float> heights)
    {
        TerrainGrid? grid = _grid;
        for (int row = 0; row < depth; row++)
        {
            float z = originZ + (row * step);
            for (int column = 0; column < width; column++)
            {
                float height = 0;
                bool found = grid is not null && grid.TryGetHeight(originX + (column * step), z, out height);
                if (!found)
                {
                    height = float.NaN;
                }

                heights[(row * width) + column] = height;
            }
        }
    }

    /// <summary>
    /// The final layers' weights by their numbers, summing to 1, into a span as long as <see cref="LayerNames"/>; how many were written,
    /// 0 outside the ground and in a hole.
    /// </summary>
    public int GetLayerWeights(float x, float z, Span<float> weights)
    {
        TerrainGrid? grid = _grid;
        if (grid is null)
        {
            return 0;
        }

        return grid.GetLayerWeights(x, z, weights);
    }

    /// <summary>The layer that weighs most at a place and its surface; false outside the ground and in a hole.</summary>
    public bool TryGetSurface(float x, float z, out int layer, out Tag surface)
    {
        layer = 0;
        surface = Tag.None;
        TerrainGrid? grid = _grid;
        if (grid is null)
        {
            return false;
        }

        Span<float> weights = stackalloc float[TerrainHead.MostLayers];
        int count = grid.GetLayerWeights(x, z, weights);
        for (int i = 1; i < count; i++)
        {
            if (weights[i] > weights[layer])
            {
                layer = i;
            }
        }

        if (count == 0)
        {
            return false;
        }

        surface = grid.Head.Layers[layer].Surface;
        return true;
    }

    /// <summary>The ground's colour as rays and the map see it, linear: its layers' mean colours by weight, times its tone and darker where it is damp.</summary>
    public bool TryGetColor(float x, float z, out Vector3 color)
    {
        TerrainGrid? grid = _grid;
        if (grid is null)
        {
            color = default;
            return false;
        }

        return grid.TryGetColor(x, z, out color);
    }

    /// <summary>Where a ray first meets the final ground, and the ground's normal there; exact where a body still waits to be made.</summary>
    public bool Raycast(in Ray ray, float distance, out Vector3 point, out Vector3 normal)
    {
        TerrainGrid? grid = _grid;
        if (grid is null || !grid.Raycast(in ray, distance, out point))
        {
            point = default;
            normal = Vector3.UnitY;
            return false;
        }

        grid.TryGetNormal(point.X, point.Z, out normal);
        return true;
    }

    /// <summary>Whether the entity is one of the ground's tiles, such as a body a ray met.</summary>
    public bool IsTile(Entity entity)
    {
        return _tiles.IsTile(entity);
    }

    /// <summary>
    /// The ground from above for a map, north (least z) at the top: its colour under a light from the north-west, RGBA a texel, holes
    /// see-through.
    /// </summary>
    public void WritePicture(Span<byte> rgba, int width, int height)
    {
        TerrainGrid grid = Loaded();
        Vector3 light = Vector3.Normalize(new Vector3(-1, 2, -1));
        float stepX = (grid.SamplesX - 1) * grid.Cell / width;
        float stepZ = (grid.SamplesZ - 1) * grid.Cell / height;
        for (int row = 0; row < height; row++)
        {
            float z = grid.Origin.Z + ((row + 0.5f) * stepZ);
            for (int column = 0; column < width; column++)
            {
                float x = grid.Origin.X + ((column + 0.5f) * stepX);
                Span<byte> texel = rgba.Slice(((row * width) + column) * 4, 4);
                Vector3 color;
                if (!grid.TryGetColor(x, z, out color))
                {
                    texel.Clear();
                    continue;
                }

                Vector3 normal;
                grid.TryGetNormal(x, z, out normal);
                float lit = 0.6f + (0.4f * MathF.Max(Vector3.Dot(normal, light), 0));
                uint shown = Srgb.Pack(color * lit);
                BinaryPrimitives.WriteUInt32LittleEndian(texel, shown);
            }
        }
    }

    /// <summary>What the ground is made of; its layers are changed with <see cref="SetLayers"/>.</summary>
    public TerrainHead Head
    {
        get
        {
            return Loaded().Head;
        }
    }

    /// <summary>The world place of the first sample, at the ground's height 0.</summary>
    public Vector3 Origin
    {
        get
        {
            return Loaded().Origin;
        }
    }

    /// <summary>How many samples a row has, west to east.</summary>
    public int SamplesX
    {
        get
        {
            return Loaded().SamplesX;
        }
    }

    /// <summary>How many rows of samples there are, north to south.</summary>
    public int SamplesZ
    {
        get
        {
            return Loaded().SamplesZ;
        }
    }

    /// <summary>The sculpted heights before any modifier, row by row, to write in place; <see cref="MarkChanged"/> then tells where.</summary>
    public Span<float> BaseHeights
    {
        get
        {
            return Loaded().BaseHeights;
        }
    }

    /// <summary>The painted layers before any modifier (<see cref="TerrainDataType.Control"/>), to write in place.</summary>
    public Span<uint> BaseControl
    {
        get
        {
            return Loaded().BaseControl;
        }
    }

    /// <summary>The painted tone and damp (<see cref="TerrainDataType.Tone"/>), to write in place.</summary>
    public Span<uint> Tone
    {
        get
        {
            return Loaded().Tone;
        }
    }

    /// <summary>The cut cells before any modifier, one less a row and a column than samples, to write in place.</summary>
    public Span<byte> BaseCells
    {
        get
        {
            return Loaded().BaseCells;
        }
    }

    /// <summary>Makes a flat ground in memory at the entity's place, in the place of one there was.</summary>
    public void Create(Entity ground, TerrainHead head)
    {
        TerrainGrid grid = new TerrainGrid(head);
        Begin(ground, string.Empty, grid);
        grid.MarkAll(TileFlags.Unsaved);
        _headChanged = true;
    }

    /// <summary>Takes the ground away, its tiles with it.</summary>
    public void Unload()
    {
        if (_grid is null)
        {
            return;
        }

        _nextChanges.Add(_grid.Box);
        _tiles.End();
        _grid = null;
        _ground = Entity.None;
        _path = string.Empty;
        _generation++;
    }

    /// <summary>
    /// Tells that base data was written, from the first sample to the last (cells for <see cref="TerrainDataType.Cells"/>), so what is
    /// made from it is made again in the next frame's Logic.
    /// </summary>
    public void MarkChanged(int firstX, int firstZ, int lastX, int lastZ, TerrainDataType data)
    {
        TerrainGrid grid = Loaded();
        TileFlags flags = TileFlags.Ground | TileFlags.Unsaved;
        if (data == TerrainDataType.Tone)
        {
            flags = TileFlags.Picture | TileFlags.Unsaved;
        }

        grid.Mark(firstX, firstZ, lastX, lastZ, flags);
    }

    /// <summary>Copies out a tile's base data of a kind, 65 rows of 65 samples or 64 of 64 cells.</summary>
    public void CopyTile(int tileX, int tileZ, TerrainDataType data, Span<byte> into)
    {
        TerrainGrid grid = Loaded();
        int side = TerrainGrid.GetSide(data);
        for (int row = 0; row < side; row++)
        {
            Span<byte> from = grid.GetRow(data, tileX, tileZ, row);
            from.CopyTo(into.Slice(row * from.Length));
        }
    }

    /// <summary>Lays back what <see cref="CopyTile"/> gave.</summary>
    public void PasteTile(int tileX, int tileZ, TerrainDataType data, ReadOnlySpan<byte> from)
    {
        TerrainGrid grid = Loaded();
        int side = TerrainGrid.GetSide(data);
        for (int row = 0; row < side; row++)
        {
            Span<byte> into = grid.GetRow(data, tileX, tileZ, row);
            ReadOnlySpan<byte> bytes = from.Slice(row * into.Length, into.Length);
            bytes.CopyTo(into);
        }

        int firstX = tileX * TerrainGrid.TileCells;
        int firstZ = tileZ * TerrainGrid.TileCells;
        MarkChanged(firstX, firstZ, firstX + side - 1, firstZ + side - 1, data);
    }

    /// <summary>Whether the tile differs from its file since the ground was loaded or saved.</summary>
    public bool IsTileUnsaved(int tileX, int tileZ)
    {
        TerrainGrid grid = Loaded();
        return (grid.Flags[(tileZ * grid.TilesX) + tileX] & TileFlags.Unsaved) != 0;
    }

    /// <summary>
    /// Writes the head when it changed and each tile that differs from its file. A tile that is flat, bare and whole has no file, nor
    /// has one the ground no longer reaches.
    /// </summary>
    public void Save(ResourceManager resources, string headPath)
    {
        if (_headChanged || headPath != _path)
        {
            DeleteOutside(resources, headPath, Loaded());
        }

        string path;
        byte[] contents;
        while (TryTakeUnsaved(headPath, out path, out contents))
        {
            if (contents.Length > 0)
            {
                resources.Write(path, contents);
            }
            else if (resources.Exists(path))
            {
                resources.Delete(path);
            }
        }
    }

    /// <summary>
    /// Gives the next of the ground's files that differs since it was loaded, saved or given, and counts it as saved: the head first,
    /// then the tiles, one that is flat, bare and whole as an empty file. False when none is left. For an editor that keeps files itself.
    /// </summary>
    public bool TryTakeUnsaved(string headPath, out string path, out byte[] contents)
    {
        TerrainGrid grid = Loaded();
        if (headPath != _path)
        {
            _path = headPath;
            _headChanged = true;
            grid.MarkAll(TileFlags.Unsaved);
        }

        if (_headChanged)
        {
            _headChanged = false;
            path = headPath;
            contents = grid.Head.ToFile(_game.Tags);
            return true;
        }

        path = string.Empty;
        contents = Array.Empty<byte>();
        int tile = 0;
        while (tile < grid.Flags.Length && (grid.Flags[tile] & TileFlags.Unsaved) == 0)
        {
            tile++;
        }

        if (tile == grid.Flags.Length)
        {
            return false;
        }

        grid.Flags[tile] &= ~TileFlags.Unsaved;
        int tileX = tile % grid.TilesX;
        int tileZ = tile / grid.TilesX;
        path = TerrainFiles.GetTilePath(headPath, tileX, tileZ);
        byte[]? file = TerrainFiles.WriteTile(grid, tileX, tileZ);
        if (file is not null)
        {
            contents = file;
        }

        return true;
    }

    /// <summary>Gives the ground other layers: names, surfaces and colours by number; what is painted keeps its numbers.</summary>
    public void SetLayers(ReadOnlySpan<TerrainLayer> layers)
    {
        TerrainGrid grid = Loaded();
        grid.Head.SetLayers(layers);
        grid.Season.Color(layers);
        grid.MarkAll(TileFlags.Ground | TileFlags.Picture);
        _headChanged = true;
    }

    /// <summary>Makes the ground so many tiles a side, what was there moved by whole tiles; what falls outside is lost, what is new is flat.</summary>
    public void Resize(int tilesX, int tilesZ, int shiftX, int shiftZ)
    {
        TerrainGrid old = Loaded();
        TerrainHead head = new TerrainHead();
        head.Cell = old.Cell;
        head.TilesX = tilesX;
        head.TilesZ = tilesZ;
        head.Material = old.Head.Material;
        head.SetLayers(old.Head.Layers);
        TerrainGrid grid = new TerrainGrid(head);
        for (int tileZ = Math.Max(0, -shiftZ); tileZ < old.TilesZ && tileZ + shiftZ < tilesZ; tileZ++)
        {
            for (int tileX = Math.Max(0, -shiftX); tileX < old.TilesX && tileX + shiftX < tilesX; tileX++)
            {
                CopyTile(old, tileX, tileZ, grid, tileX + shiftX, tileZ + shiftZ);
            }
        }

        Entity ground = _ground;
        string path = _path;
        Begin(ground, path, grid);
        grid.MarkAll(TileFlags.Unsaved);
        _headChanged = true;
    }

    /// <summary>Makes everything that waits now, however much it is: a load screen, a test.</summary>
    public void SettleNow()
    {
        if (_grid is null)
        {
            return;
        }

        FollowEntity(_grid);
        FollowSeason(_grid);
        MakeFinal(_grid, _nextChanges);
        _tiles.Make(_grid, Focus, int.MaxValue, false);
        _tiles.ShowColors(_grid, float.MaxValue);
        _isFresh = false;
    }

    /// <summary>Makes all of a ground loaded since the last call, once whatever shapes it was read too, so it is never seen half made.</summary>
    internal void SettleLoaded()
    {
        if (_isFresh)
        {
            SettleNow();
        }
    }

    /// <summary>The loaded ground itself, for the brushes.</summary>
    internal TerrainGrid Grid
    {
        get
        {
            return Loaded();
        }
    }

    /// <summary>The ground's colour from above as the scene shows it; none in a game that draws nothing.</summary>
    internal GroundPicture? Colors
    {
        get
        {
            return _tiles.Colors;
        }
    }

    /// <summary>What waits of each tile, for tests and tools.</summary>
    internal ReadOnlySpan<TileFlags> Waiting
    {
        get
        {
            return Loaded().Flags;
        }
    }

    /// <summary>Whether a living entity other than this one has the ground; a destroyed one may still, as a travel loads one scene over another.</summary>
    internal bool StandsAnother(Entity entity)
    {
        return _grid is not null && _ground != entity && _game.Entities.IsAlive(_ground);
    }

    /// <summary>Loads the ground of a file at the entity's place, in the place of one there was; false, and told, when there is none to load.</summary>
    internal bool Load(Entity ground, string path, List<string> problems)
    {
        TerrainGrid? grid = TerrainFiles.Load(_game.Engine.Resources, path, _game.Tags, problems);
        if (grid is null)
        {
            return false;
        }

        Begin(ground, path, grid);
        _headChanged = false;
        return true;
    }

    /// <summary>A frame: last frame's changes go, the final ground is made where the base or a modifier changed, and some tiles after it.</summary>
    internal void Update()
    {
        if (_grid is not null)
        {
            FollowEntity(_grid);
        }

        _changes.Clear();
        _changes.AddRange(_nextChanges);
        _nextChanges.Clear();
        if (_grid is null)
        {
            _modifiers.Refresh(null);
            return;
        }

        MakeFinal(_grid, _changes);
        int most = TerrainTiles.PerFrame;
        if (FollowSeason(_grid) || _isFresh)
        {
            most = int.MaxValue;
            _isFresh = false;
        }

        _tiles.Make(_grid, Focus, most, HoldsBodies);
        _tiles.ShowColors(_grid, _game.Engine.Time.ElapsedSeconds);
    }

    // The layers take the colours of the mood's season; true when it jumped, as to another day, so no tile is seen behind the others.
    private bool FollowSeason(TerrainGrid grid)
    {
        if (_game.Direction is null)
        {
            return false;
        }

        LightingMood mood = _game.Direction.Mood.Current;
        bool isJump;
        if (!grid.Season.Follow(grid.Head.Layers, mood.LeafTurn, mood.LeafFall, out isJump))
        {
            return false;
        }

        grid.MarkAll(TileFlags.Picture);
        return isJump;
    }

    internal void Dispose()
    {
        Unload();
        _game.Engine.Resources.Changed -= FollowFile;
    }

    private static void CopyTile(TerrainGrid from, int fromX, int fromZ, TerrainGrid to, int toX, int toZ)
    {
        for (TerrainDataType data = TerrainDataType.Heights; data <= TerrainDataType.Cells; data++)
        {
            int side = TerrainGrid.GetSide(data);
            for (int row = 0; row < side; row++)
            {
                Span<byte> old = from.GetRow(data, fromX, fromZ, row);
                Span<byte> into = to.GetRow(data, toX, toZ, row);
                old.CopyTo(into);
            }
        }
    }

    private static void DeleteOutside(ResourceManager resources, string headPath, TerrainGrid grid)
    {
        string folder = TerrainFiles.GetTileFolder(headPath);
        string[] files = resources.List(folder, "*" + TerrainFiles.TileExtension);
        for (int i = 0; i < files.Length; i++)
        {
            int tileX;
            int tileZ;
            if (TerrainFiles.TryParseTilePath(files[i], out tileX, out tileZ) && (tileX >= grid.TilesX || tileZ >= grid.TilesZ))
            {
                resources.Delete(files[i]);
            }
        }
    }

    private TerrainGrid Loaded()
    {
        if (_grid is null)
        {
            throw new InvalidOperationException("No ground is loaded.");
        }

        return _grid;
    }

    private void Begin(Entity ground, string path, TerrainGrid grid)
    {
        Unload();
        _ground = ground;
        _path = path;
        _turnTold = false;
        grid.Origin = _game.Transforms.GetWorldPosition(ground);
        grid.MarkAll(TileFlags.Waiting);
        MakeFinal(grid, null);
        _tiles.Begin(grid, ground);
        _grid = grid;
        _isFresh = true;
        _generation++;
        _nextChanges.Add(grid.Box);
    }

    private void MakeFinal(TerrainGrid grid, List<Bounds>? changes)
    {
        _modifiers.Refresh(grid);
        for (int tile = 0; tile < grid.Flags.Length; tile++)
        {
            if ((grid.Flags[tile] & TileFlags.Ground) == 0)
            {
                continue;
            }

            int tileX = tile % grid.TilesX;
            int tileZ = tile / grid.TilesX;
            Bounds changed = MakeTile(grid, tileX, tileZ);
            grid.Flags[tile] &= ~TileFlags.Ground;
            if (changes is not null && !changed.IsEmpty)
            {
                changes.Add(changed);
            }
        }
    }

    private Bounds MakeTile(TerrainGrid grid, int tileX, int tileZ)
    {
        int firstX = tileX * TerrainGrid.TileCells;
        int firstZ = tileZ * TerrainGrid.TileCells;
        for (int row = 0; row < TerrainGrid.TileSamples; row++)
        {
            int from = ((firstZ + row) * grid.SamplesX) + firstX;
            int into = row * TerrainGrid.TileSamples;
            Array.Copy(grid.BaseHeights, from, _heights, into, TerrainGrid.TileSamples);
            Array.Copy(grid.BaseControl, from, _control, into, TerrainGrid.TileSamples);
        }

        for (int row = 0; row < TerrainGrid.TileCells; row++)
        {
            int from = ((firstZ + row) * (grid.SamplesX - 1)) + firstX;
            Array.Copy(grid.BaseCells, from, _cells, row * TerrainGrid.TileCells, TerrainGrid.TileCells);
        }

        ReadOnlySpan<Modifier> modifiers = _modifiers.Order;
        _raster.Lay(grid, tileX, tileZ, modifiers, _heights, _control, _cells);
        return grid.SetFinal(tileX, tileZ, _heights, _control, _cells);
    }

    // The ground stands at its entity, never turned nor scaled: its samples lie on the world's axes.
    private void FollowEntity(TerrainGrid grid)
    {
        TransformManager transforms = _game.Transforms;
        if (!transforms.Has(_ground))
        {
            return;
        }

        Transform local = transforms.GetLocal(_ground);
        if (local.Rotation != Quaternion.Identity || local.Scale != Vector3.One)
        {
            if (!_turnTold)
            {
                _log.Write(LogLevel.Warning, "The ground " + _path + " is turned or scaled, which a ground can't be, so it is put straight.");
                _turnTold = true;
            }

            local.Rotation = Quaternion.Identity;
            local.Scale = Vector3.One;
            transforms.SetLocal(_ground, in local);
        }

        Vector3 place = transforms.GetWorldPosition(_ground);
        if (place == grid.Origin)
        {
            return;
        }

        _nextChanges.Add(grid.Box);
        grid.Origin = place;
        _nextChanges.Add(grid.Box);
        grid.MarkAll(TileFlags.Ground | TileFlags.Body);
    }

    // A head changed by another hand makes the ground anew; one that says what this one does was written by Save.
    private void FollowFile(string path)
    {
        if (_grid is null || _path.Length == 0 || !ResourcePath.Comparer.Equals(path, _path))
        {
            return;
        }

        byte[] own = _grid.Head.ToFile(_game.Tags);
        ResourceManager resources = _game.Engine.Resources;
        if (resources.Exists(path) && resources.ReadBytes(path).AsSpan().SequenceEqual(own))
        {
            return;
        }

        List<string> problems = new List<string>();
        Load(_ground, _path, problems);
        for (int i = 0; i < problems.Count; i++)
        {
            _log.Write(LogLevel.Warning, problems[i]);
        }
    }
}
