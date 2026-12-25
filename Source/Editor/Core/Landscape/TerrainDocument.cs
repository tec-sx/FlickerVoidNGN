using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Game;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Editor.Core.Landscape;

/// <summary>
/// The open scene's ground as the editor keeps it. The game holds the ground itself; after each edit its changed files are laid here,
/// over the game's own, so the scene loaded again shows the edits, and among the unsaved content, so they are listed, saved and
/// discarded as every other file.
/// </summary>
public sealed class TerrainDocument
{
    /// <summary>The kind a ground's entity has a row of, and those of the shapes laid over it.</summary>
    public const string Kind = "terrain";
    public const string PathKind = "terrainPath";
    public const string AreaKind = "terrainArea";

    public const string EntityName = "Ground";

    private const string MaterialFolder = "Materials/Ground/";
    private const string TileFolderEnd = ".tiles";

    private readonly EditorScene _scene;

    // The files laid for this scene's grounds, and those unsaved that wait while an undo has their ground out of the scene.
    private readonly HashSet<string> _laid = new HashSet<string>(ResourcePath.Comparer);
    private readonly Dictionary<string, byte[]> _aside = new Dictionary<string, byte[]>(ResourcePath.Comparer);
    private string? _laidScene;
    private UnsavedContent? _content;

    public TerrainDocument(EditorScene scene)
    {
        _scene = scene;
        scene.History.Applied += FollowHistory;
    }

    /// <summary>The editor's content, where the ground's unsaved files wait; none while a viewport is shown without a window, and nothing is saved then.</summary>
    public UnsavedContent? Content
    {
        get { return _content; }
        set
        {
            if (_content is not null)
            {
                _content.Restored -= TakeBack;
            }

            _content = value;
            if (value is not null)
            {
                value.Restored += TakeBack;
            }
        }
    }

    /// <summary>Whether the game has the Terrain extension.</summary>
    public bool IsOffered
    {
        get { return FindExtension() is not null; }
    }

    /// <summary>The scene's ground, or null when it has none.</summary>
    public TerrainTable? Table
    {
        get
        {
            TerrainExtension? extension = FindExtension();
            if (extension is null || !extension.Table.HasGround)
            {
                return null;
            }

            return extension.Table;
        }
    }

    /// <summary>The scene's entity with the ground, or null.</summary>
    public SceneEntity? FindEntity()
    {
        IReadOnlyList<SceneEntity> entities = _scene.Entities;
        for (int i = 0; i < entities.Count; i++)
        {
            if (entities[i].Entry[Kind] is not null)
            {
                return entities[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Makes a flat ground, so many metres a side about the scene's origin: its file beside the scene's, a material of its own to paint
    /// in and an entity that stands it in the scene. Null, and why, when it can't.
    /// </summary>
    public SceneEntity? Create(int metres, float cell, out string problem)
    {
        problem = string.Empty;
        string? scene = _scene.ScenePath;
        if (scene is null)
        {
            problem = "Open a scene before creating a ground: double-click one in the content browser.";
            return null;
        }

        if (!IsOffered)
        {
            problem = "The game has no Terrain extension: add it to its modules, then compile.";
            return null;
        }

        if (FindEntity() is not null)
        {
            problem = "The scene has its ground already, and a scene has one. Resize it on the Ground tab.";
            return null;
        }

        int tiles = GetTiles(metres, cell);
        if (tiles < 1 || tiles > TerrainHead.MostTiles)
        {
            problem = "A ground of " + metres + " m needs a larger cell: choose another on the Ground tab.";
            return null;
        }

        string path = FindFreePath(scene.Replace('\\', '/'));
        string name = Path.GetFileNameWithoutExtension(path);
        TerrainHead head = new TerrainHead();
        head.Cell = cell;
        head.TilesX = tiles;
        head.TilesZ = tiles;
        head.Material = MaterialFolder + name + ".slmat";
        head.SetDefaultLayers(_scene.Game.Tags);
        string material = "{\n  \"parent\": \"" + TerrainHead.DefaultMaterial + "\",\n  \"parameters\": {}\n}\n";
        LayFile(head.Material, Encoding.UTF8.GetBytes(material));
        LayFile(path, head.ToFile(_scene.Game.Tags));

        // Doubles, as a file read again has: the scene reads its places so.
        double corner = -metres / 2.0;
        JsonObject transform = new JsonObject();
        transform["position"] = new JsonArray(corner, 0.0, corner);
        JsonObject row = new JsonObject();
        row["file"] = path;
        JsonObject entry = new JsonObject();
        entry["name"] = EntityName;
        entry["transform"] = transform;
        entry[Kind] = row;
        return _scene.AddEntity(entry);
    }

    /// <summary>How many tiles a side a ground of the size has; 0 when it does not come out whole.</summary>
    public static int GetTiles(int metres, float cell)
    {
        float tile = cell * TileCells;
        float tiles = metres / tile;
        if (tiles != MathF.Floor(tiles))
        {
            return 0;
        }

        return (int)tiles;
    }

    /// <summary>The cells a tile has a side.</summary>
    public const int TileCells = 64;

    /// <summary>
    /// The sculpted ground's height at a place, without what paths, areas, rivers and pads lay over it, so a shape's point follows the
    /// ground and not itself; false outside.
    /// </summary>
    public bool TryGetBaseHeight(float x, float z, out float height)
    {
        height = 0;
        TerrainTable? table = Table;
        if (table is null)
        {
            return false;
        }

        float cellX = (x - table.Origin.X) / table.Cell;
        float cellZ = (z - table.Origin.Z) / table.Cell;
        if (cellX < 0 || cellZ < 0 || cellX > table.SamplesX - 1 || cellZ > table.SamplesZ - 1)
        {
            return false;
        }

        int column = Math.Min((int)cellX, table.SamplesX - 2);
        int row = Math.Min((int)cellZ, table.SamplesZ - 2);
        float right = cellX - column;
        float down = cellZ - row;
        int first = (row * table.SamplesX) + column;
        Span<float> heights = table.BaseHeights;
        float upper = float.Lerp(heights[first], heights[first + 1], right);
        float lower = float.Lerp(heights[first + table.SamplesX], heights[first + table.SamplesX + 1], right);
        height = float.Lerp(upper, lower, down) + table.Origin.Y;
        return true;
    }

    /// <summary>Lays the ground's files that changed since the last call; after a stroke, an undo and every other edit of it.</summary>
    public void Lay()
    {
        TerrainTable? table = Table;
        if (table is null || table.Path.Length == 0)
        {
            return;
        }

        string head = table.Path;
        string path;
        byte[] contents;
        while (table.TryTakeUnsaved(head, out path, out contents))
        {
            if (contents.Length > 0 || Resources.Exists(path))
            {
                LayFile(path, contents);
            }
        }
    }

    /// <summary>
    /// Grows the ground by whole tiles on each side, or trims it by a negative number; what was there stays where it is in the world.
    /// One step of the scene's history. False, and why, when the size is none a ground can have.
    /// </summary>
    public bool Resize(int west, int east, int north, int south, out string problem)
    {
        problem = string.Empty;
        TerrainTable? table = Table;
        SceneEntity? entity = FindEntity();
        if (table is null || entity is null)
        {
            problem = "The scene has no ground to resize: create one first.";
            return false;
        }

        int tilesX = table.Head.TilesX + west + east;
        int tilesZ = table.Head.TilesZ + north + south;
        if (tilesX < 1 || tilesZ < 1 || tilesX > TerrainHead.MostTiles || tilesZ > TerrainHead.MostTiles)
        {
            problem = "That would make the ground " + tilesX + " by " + tilesZ + " tiles; it can have 1 to " + TerrainHead.MostTiles + " a side.";
            return false;
        }

        if (west == 0 && east == 0 && north == 0 && south == 0)
        {
            return true;
        }

        TerrainResizeStep step = new TerrainResizeStep(this, table, tilesX, tilesZ, west, north);
        if (step.Size > _scene.History.MaxBytes)
        {
            problem = "That trims more of the ground than an undo can bring back: trim it in smaller steps.";
            return false;
        }

        _scene.History.BeginGroup("Resize ground");
        step.Redo();
        _scene.History.Record(step);
        float tile = table.Cell * TileCells;
        Straylight.Framework.Entities.Transform place = _scene.GetLocalTransform(entity);
        place.Position -= new Vector3(west * tile, 0, north * tile);
        _scene.SetLocalTransform(entity, in place);
        _scene.History.EndGroup();
        Lay();
        return true;
    }

    /// <summary>Takes back the files of tiles a trimmed ground no longer reaches.</summary>
    internal void DropOutside(int oldX, int oldZ, int tilesX, int tilesZ)
    {
        TerrainTable? table = Table;
        if (table is null)
        {
            return;
        }

        string folder = Path.ChangeExtension(table.Path, TileFolderEnd);
        for (int tileZ = 0; tileZ < oldZ; tileZ++)
        {
            for (int tileX = 0; tileX < oldX; tileX++)
            {
                string path = folder + "/x" + tileX.ToString("00") + "z" + tileZ.ToString("00") + ".sltile";
                if ((tileX >= tilesX || tileZ >= tilesZ) && Resources.Exists(path))
                {
                    LayFile(path, Array.Empty<byte>());
                }
            }
        }
    }

    /// <summary>Changes the ground's layers, as one undo step.</summary>
    public void SetLayers(string name, ReadOnlySpan<TerrainLayer> layers)
    {
        TerrainTable? table = Table;
        if (table is null)
        {
            return;
        }

        TerrainLayersStep step = new TerrainLayersStep(name, this, table.Layers, layers);
        step.Redo();
        _scene.History.Record(step);
        Lay();
    }

    /// <summary>Records a step in the scene's history.</summary>
    internal void Record(UndoStep step)
    {
        _scene.History.Record(step);
    }

    /// <summary>Writes the ground's unsaved files, its material's too.</summary>
    public void Save()
    {
        UnsavedContent? content = _content;
        TerrainTable? table = Table;
        if (content is null || table is null)
        {
            return;
        }

        IReadOnlyList<string> paths = content.UnsavedPaths;
        for (int i = 0; i < paths.Count; i++)
        {
            string path = paths[i];
            if (IsOwn(path, table) || ResourcePath.Comparer.Equals(path, table.Head.Material))
            {
                content.Save(path);
            }
        }
    }

    /// <summary>The head a tile's file belongs to, or null for any other file.</summary>
    public static string? FindHead(string path)
    {
        if (!path.EndsWith(".sltile", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // Cut by hand, as the framework's own call turns a content path's slashes round on Windows.
        int end = path.LastIndexOf('/');
        if (end < 0)
        {
            return null;
        }

        string folder = path.Substring(0, end);
        return Path.ChangeExtension(folder, TerrainHead.Extension);
    }

    private ResourceManager Resources
    {
        get { return _scene.Game.Engine.Resources; }
    }

    private static bool IsOwn(string path, TerrainTable table)
    {
        string? head = FindHead(path);
        if (head is null)
        {
            head = path;
        }

        return ResourcePath.Comparer.Equals(head.Replace('\\', '/'), table.Path);
    }

    private TerrainExtension? FindExtension()
    {
        TerrainExtension? extension;
        _scene.Game.Modules.TryGet(out extension);
        return extension;
    }

    // Beside the scene's file and named as it is; a scene whose ground was taken away keeps that one's files, so the next has a number.
    private string FindFreePath(string scene)
    {
        string start = Path.ChangeExtension(scene, null);
        string path = start + TerrainHead.Extension;
        int number = 2;
        while (Resources.Exists(path))
        {
            path = start + " " + number + TerrainHead.Extension;
            number++;
        }

        return path;
    }

    private void LayFile(string path, byte[] contents)
    {
        FollowScene();
        _laid.Add(path);
        _scene.ShowFile(path, contents);
        if (_content is not null)
        {
            _content.Keep(path, contents);
        }
    }

    private void FollowHistory()
    {
        FollowScene();
        if (_content is not null && FindEntity() is null)
        {
            SetAside(_content);
        }
        else if (_content is not null && _aside.Count > 0)
        {
            foreach (KeyValuePair<string, byte[]> file in _aside)
            {
                _content.Keep(file.Key, file.Value);
            }

            _aside.Clear();
        }

        Lay();
    }

    // A ground that is not in the scene has nothing to save; the game keeps its files, so a redo finds them.
    private void SetAside(UnsavedContent content)
    {
        foreach (string path in _laid)
        {
            if (content.IsUnsaved(path))
            {
                _aside[path] = content.Read(path);
                content.Release(path);
            }
        }
    }

    // What was laid for another scene stays as it is.
    private void FollowScene()
    {
        if (_laidScene != _scene.ScenePath)
        {
            _laidScene = _scene.ScenePath;
            _laid.Clear();
            _aside.Clear();
        }
    }

    // The editor's content went back to what the disk has: so does the ground, with the scene that stands it.
    private void TakeBack(string fullPath)
    {
        UnsavedContent content = _content!;
        string path = Path.GetRelativePath(content.RootDirectory, fullPath).Replace('\\', '/');
        if (FindHead(path) is null && !path.EndsWith(TerrainHead.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        byte[] contents = Array.Empty<byte>();
        if (File.Exists(fullPath))
        {
            contents = File.ReadAllBytes(fullPath);
        }

        _scene.ShowFile(path, contents);
        _scene.ShowAgain();
    }
}
