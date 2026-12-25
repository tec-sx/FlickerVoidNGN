using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Coats;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Editor.Core.Paint;

/// <summary>
/// The open scene's painted layers as the editor keeps them: which thing a stroke on a look paints, its layers and the file its paint
/// is in, beside the scene's. The game holds the paint; after each stroke its file is laid over the game's own and among the unsaved
/// content, so it is listed, saved and discarded as every other file.
/// </summary>
public sealed class CoatDocument
{
    public const string Kind = "coat";

    private const string FileKey = "file";
    private const string LayersKey = "layers";

    // What Windows takes in no file's name.
    private const string Forbidden = "<>:\"/\\|?*";

    private readonly EditorScene _scene;

    // The files laid for this scene, and those unsaved that wait while nothing in it wears their paint, as after an undo.
    private readonly HashSet<string> _laid = new HashSet<string>(ResourcePath.Comparer);
    private readonly Dictionary<string, byte[]> _aside = new Dictionary<string, byte[]>(ResourcePath.Comparer);
    private string? _laidScene;
    private UnsavedContent? _content;

    public CoatDocument(EditorScene scene)
    {
        _scene = scene;
        scene.History.Changed += FollowHistory;
        scene.History.Applied += FollowHistory;
    }

    /// <summary>The editor's content, where the unsaved files wait; none while a viewport is shown without a window, and nothing is saved then.</summary>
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

    private Straylight.Framework.Game Game
    {
        get { return _scene.Game; }
    }

    private CoatTable Coats
    {
        get { return _scene.Game.Graphics!.Coats; }
    }

    private ResourceManager Resources
    {
        get { return _scene.Game.Engine.Resources; }
    }

    /// <summary>
    /// What a stroke on a look paints: what wears the look's paint already, else what is selected of all the look hangs under up to what
    /// moves by itself, else the nearest of them that is in the scene. Null, and why, when the scene can't keep paint for it.
    /// </summary>
    public SceneEntity? FindThing(Entity look, out string problem)
    {
        problem = string.Empty;
        Entity worn = Coats.Find(look, RenderLayers.World);
        if (!worn.IsNone)
        {
            SceneEntity? wearer = FindPlaced(worn);
            if (wearer is null)
            {
                problem = Tell(look, " is painted in its template: open the template to change its paint.");
            }

            return wearer;
        }

        Entity carrier = Game.Transforms.GetCarrier(look);
        SceneEntity? nearest = null;
        Entity above = look;
        while (!above.IsNone)
        {
            SceneEntity? placed = FindPlaced(above);
            if (placed is not null && _scene.Selection.Contains(placed))
            {
                return placed;
            }

            if (nearest is null)
            {
                nearest = placed;
            }

            if (above == carrier)
            {
                break;
            }

            above = Game.Transforms.GetParent(above);
        }

        if (nearest is null)
        {
            problem = Tell(look, " has a part here that moves by itself and is not in the scene, so its paint can't be kept.");
        }

        return nearest;
    }

    /// <summary>Whether a look wears the thing's paint, or would once the thing has some (<see cref="CoatTable.Find"/>).</summary>
    public bool Wears(Entity look, Entity thing)
    {
        Entity worn = Coats.Find(look, RenderLayers.World);
        Entity carrier = Game.Transforms.GetCarrier(look);
        Entity above = look;
        while (!above.IsNone)
        {
            if (above == thing)
            {
                return true;
            }

            if (above == worn || above == carrier)
            {
                return false;
            }

            above = Game.Transforms.GetParent(above);
        }

        return false;
    }

    /// <summary>What wears a thing's paint: something it hangs under that has some, else the thing itself.</summary>
    public SceneEntity FindWearer(SceneEntity thing)
    {
        Entity entity = FindEntity(thing);
        Entity worn = entity.IsNone ? entity : Coats.Find(entity, RenderLayers.World);
        SceneEntity? wearer = worn.IsNone ? null : FindPlaced(worn);
        return wearer is null ? thing : wearer;
    }

    /// <summary>The thing in the game that shows the scene; none when it doesn't.</summary>
    public Entity FindEntity(SceneEntity thing)
    {
        EntityId id;
        return EntityId.TryParse(thing.Id, out id) ? Game.Names.Find(id) : Entity.None;
    }

    /// <summary>The paint a thing wears in the game; null without any.</summary>
    public Coat? FindCoat(SceneEntity thing)
    {
        Entity entity = FindEntity(thing);
        return entity.IsNone || !Coats.Has(entity) ? null : Coats.Get(entity).Coat;
    }

    /// <summary>How many cells of its paint a metre of a thing has.</summary>
    public float GetCells(SceneEntity thing)
    {
        Entity entity = FindEntity(thing);
        Coat? coat = FindCoat(thing);
        if (coat is null)
        {
            return 1 / Coat.DefaultCell;
        }

        Matrix4x4 world = Game.Transforms.GetWorld(entity);
        Matrix4x4 toCells = coat.GetWorldToCells(in world);
        return GetScale(in toCells);
    }

    /// <summary>How much longer a length comes out of a matrix on average.</summary>
    internal static float GetScale(in Matrix4x4 matrix)
    {
        float volume = MathF.Abs(matrix.GetDeterminant());
        return MathF.Cbrt(volume);
    }

    /// <summary>The file a thing's paint is in; empty without one.</summary>
    public string FindFile(SceneEntity thing)
    {
        return ReadFile(FindRow(thing));
    }

    /// <summary>The materials of a thing's layers, that of layer 1 first; empty where a layer has none.</summary>
    public List<string> GetLayers(SceneEntity thing)
    {
        List<string> materials = new List<string>();
        JsonObject? row = FindRow(thing);
        JsonArray? layers = row is null ? null : row[LayersKey] as JsonArray;
        for (int index = 0; layers is not null && index < layers.Count; index++)
        {
            string material = ReadText(layers[index]);
            materials.Add(material);
        }

        return materials;
    }

    /// <summary>How many layers the thing's own row has.</summary>
    public static int CountLayers(SceneEntity thing)
    {
        JsonObject? row = thing.Entry[Kind] as JsonObject;
        JsonArray? layers = row is null ? null : row[LayersKey] as JsonArray;
        return layers is null ? 0 : layers.Count;
    }

    /// <summary>The materials of all the layers there are in the scene, each once.</summary>
    public List<string> FindMaterials()
    {
        List<string> materials = new List<string>();
        ReadOnlySpan<Entity> wearers = Coats.Entities;
        for (int index = 0; index < wearers.Length; index++)
        {
            if (Coats.GetLayer(wearers[index]) != RenderLayers.World)
            {
                continue;
            }

            Material?[] layers = Coats.Get(wearers[index]).Layers;
            for (int layer = 0; layer < layers.Length; layer++)
            {
                Material? material = layers[layer];
                if (material is not null && !materials.Contains(material.Name))
                {
                    materials.Add(material.Name);
                }
            }
        }

        return materials;
    }

    /// <summary>The number of a thing's layer of a material; 0 for none.</summary>
    public int FindLayer(SceneEntity thing, string material)
    {
        List<string> materials = GetLayers(thing);
        for (int index = 0; index < materials.Count; index++)
        {
            if (ResourcePath.Comparer.Equals(materials[index], material))
            {
                return index + 1;
            }
        }

        return 0;
    }

    /// <summary>
    /// Readies a thing for a stroke: a file of its own for its paint, when it has none, when others wear the same or when its template
    /// has it, and a layer of the material when one is given. False when there is nothing to work on, or with the problem.
    /// </summary>
    public bool Prepare(SceneEntity thing, string? material, out string problem)
    {
        problem = string.Empty;
        JsonObject? worn = FindRow(thing);
        if (worn is null && material is null)
        {
            return false;
        }

        JsonObject row = worn is null ? new JsonObject() : (JsonObject)worn.DeepClone();
        bool isChanged = false;
        Coat? coat = FindCoat(thing);
        if (coat is null || !IsOwn(thing, ReadFile(row)))
        {
            string path = FindFreePath(thing);
            if (coat is null)
            {
                coat = new Coat(Coat.DefaultCell, FindSize(thing));
            }

            Lay(path, coat);
            row[FileKey] = path;
            isChanged = true;
        }

        if (material is not null && FindLayer(thing, material) == 0)
        {
            JsonArray? layers = row[LayersKey] as JsonArray;
            if (layers is null)
            {
                layers = new JsonArray();
                row[LayersKey] = layers;
            }

            if (layers.Count >= Coat.MostLayers)
            {
                problem = thing.Name + " has " + layers.Count + " layers, the most there can be: take one away on the Layers tab.";
                return false;
            }

            layers.Add((JsonNode)material);
            isChanged = true;
        }

        if (isChanged)
        {
            _scene.SetComponent(thing, Kind, row);
            _scene.ShowChanges();
        }

        return FindCoat(thing) is not null;
    }

    /// <summary>Makes what a stroke changed of the paint in a file one step of the scene's history, and lays the file; false when that is nothing.</summary>
    public bool Record(string name, string path, Coat before, Coat after)
    {
        List<CoatBrickEdit> edits = Compare(before, after);
        if (edits.Count == 0)
        {
            return false;
        }

        Lay(path, after);
        CoatStep step = new CoatStep(name, this, path, edits);
        _scene.History.Record(step);
        return true;
    }

    /// <summary>Takes a layer and all its paint off a thing, as one step.</summary>
    public void RemoveLayer(SceneEntity thing, int layer)
    {
        MoveLayer("Remove layer", thing, layer, 0);
    }

    /// <summary>Lays a layer over or under others, by the number it is to have, as one step.</summary>
    public void MoveLayer(SceneEntity thing, int layer, int number)
    {
        MoveLayer("Move layer", thing, layer, number);
    }

    /// <summary>Gives a layer another material, under which its paint stays, as one step; false when another layer of the thing has it already.</summary>
    public bool SetMaterial(SceneEntity thing, int layer, string material)
    {
        int other = FindLayer(thing, material);
        if (other > 0)
        {
            return other == layer;
        }

        JsonObject row = (JsonObject)FindRow(thing)!.DeepClone();
        JsonArray layers = (JsonArray)row[LayersKey]!;
        layers[layer - 1] = material;
        _scene.History.BeginGroup("Change layer's material");
        _scene.SetComponent(thing, Kind, row);
        _scene.History.EndGroup();
        return true;
    }

    /// <summary>Shows what the file has again, as after a stroke that is dropped.</summary>
    public void ShowAgain(string path)
    {
        byte[] contents = ReadBytes(path);
        _scene.ShowFile(path, contents);
    }

    /// <summary>Writes the unsaved files of what is painted in the scene.</summary>
    public void Save()
    {
        if (_content is null)
        {
            return;
        }

        foreach (string path in _laid)
        {
            if (_content.IsUnsaved(path))
            {
                _content.Save(path);
            }
        }
    }

    /// <summary>Gives a file's bricks what they had before their edits or after.</summary>
    internal void Paste(string path, List<CoatBrickEdit> edits, bool after)
    {
        Coat coat = Read(path);
        for (int index = 0; index < edits.Count; index++)
        {
            CoatBrickEdit edit = edits[index];
            if (after)
            {
                coat.Put(edit.Key, edit.LayersAfter, edit.After);
            }
            else
            {
                coat.Put(edit.Key, edit.LayersBefore, edit.Before);
            }
        }

        Lay(path, coat);
    }

    private static List<CoatBrickEdit> Compare(Coat before, Coat after)
    {
        List<CoatBrickEdit> edits = new List<CoatBrickEdit>();
        for (int brick = 0; brick < before.Count; brick++)
        {
            uint key = before.GetKey(brick);
            int now = after.Find(key);
            Span<byte> had = before.GetSamples(brick);
            if (now >= 0 && after.GetLayers(now) == before.GetLayers(brick) && had.SequenceEqual(after.GetSamples(now)))
            {
                continue;
            }

            CoatBrickEdit edit = new CoatBrickEdit(key);
            edit.LayersBefore = before.GetLayers(brick);
            edit.Before = had.ToArray();
            if (now >= 0)
            {
                edit.LayersAfter = after.GetLayers(now);
                edit.After = after.GetSamples(now).ToArray();
            }

            edits.Add(edit);
        }

        for (int brick = 0; brick < after.Count; brick++)
        {
            uint key = after.GetKey(brick);
            if (before.Find(key) < 0)
            {
                CoatBrickEdit edit = new CoatBrickEdit(key);
                edit.LayersAfter = after.GetLayers(brick);
                edit.After = after.GetSamples(brick).ToArray();
                edits.Add(edit);
            }
        }

        return edits;
    }

    private static string ReadFile(JsonObject? row)
    {
        return row is null ? string.Empty : ReadText(row[FileKey]);
    }

    private static string ReadText(JsonNode? node)
    {
        JsonValue? value = node as JsonValue;
        string? text;
        return value is not null && value.TryGetValue(out text) ? text : string.Empty;
    }

    private static byte[] Write(Coat coat)
    {
        using MemoryStream stream = new MemoryStream();
        coat.Save(stream);
        return stream.ToArray();
    }

    // The number 0 takes the layer away with its paint.
    private void MoveLayer(string name, SceneEntity thing, int layer, int number)
    {
        int count = GetLayers(thing).Count;
        string problem;
        if (layer < 1 || layer > count || number < 0 || number > count || number == layer)
        {
            return;
        }

        _scene.History.BeginGroup(name);
        if (Prepare(thing, null, out problem))
        {
            // Those between move up into its place or down out of its way.
            byte[] numbers = new byte[count + 1];
            for (int other = 1; other <= count; other++)
            {
                int moved = other;
                if (other > layer && (number == 0 || other <= number))
                {
                    moved--;
                }
                else if (other < layer && number != 0 && other >= number)
                {
                    moved++;
                }

                numbers[other] = (byte)moved;
            }

            numbers[layer] = (byte)number;
            string path = FindFile(thing);
            Coat after = Read(path);
            Coat before = after.Copy();
            after.Renumber(numbers);
            Record(name, path, before, after);
            JsonObject row = (JsonObject)FindRow(thing)!.DeepClone();
            JsonArray layers = (JsonArray)row[LayersKey]!;
            JsonNode? taken = layers[layer - 1];
            layers.RemoveAt(layer - 1);
            if (number > 0)
            {
                layers.Insert(number - 1, taken);
            }

            _scene.SetComponent(thing, Kind, row);
        }

        _scene.History.EndGroup();
    }

    private SceneEntity? FindPlaced(Entity entity)
    {
        EntityId id = Game.Names.GetId(entity);
        return id.IsNone ? null : _scene.FindById(id.ToString());
    }

    // Of the nearest thing the scene has that a look hangs under, by its name.
    private string Tell(Entity look, string problem)
    {
        Entity above = look;
        while (!above.IsNone)
        {
            SceneEntity? placed = FindPlaced(above);
            if (placed is not null)
            {
                return placed.Name + problem;
            }

            above = Game.Transforms.GetParent(above);
        }

        return "The game made this itself: paint is kept for what is in the scene.";
    }

    // The thing's own row, or the one its template gives it as the game writes it.
    private JsonObject? FindRow(SceneEntity thing)
    {
        JsonObject? row = thing.Entry[Kind] as JsonObject;
        return row is not null ? row : _scene.GetWrittenComponent(thing, Kind);
    }

    // A thing copied, its scene copied or a template used names a file that is another's too: a stroke would paint both.
    private bool IsOwn(SceneEntity thing, string path)
    {
        if (thing.Entry[Kind] is null || !path.StartsWith(FindFolder(), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        IReadOnlyList<SceneEntity> entities = _scene.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            string other = ReadFile(entities[index].Entry[Kind] as JsonObject);
            if (entities[index] != thing && ResourcePath.Comparer.Equals(other, path))
            {
                return false;
            }
        }

        return true;
    }

    private string FindFolder()
    {
        string scene = _scene.ScenePath!.Replace('\\', '/');
        return Path.ChangeExtension(scene, null) + "/";
    }

    // Named as the thing; a file no thing names any more keeps its paint, unless it has none, so the next has a number.
    private string FindFreePath(SceneEntity thing)
    {
        StringBuilder name = new StringBuilder();
        foreach (char letter in thing.Name)
        {
            bool isTaken = Forbidden.Contains(letter) || char.IsControl(letter);
            name.Append(isTaken ? '_' : letter);
        }

        string start = FindFolder() + name.ToString().Trim(' ', '.');
        string path = start + Coat.Extension;
        int number = 2;
        while (Resources.Exists(path) && !IsFree(path))
        {
            path = start + " " + number + Coat.Extension;
            number++;
        }

        return path;
    }

    private bool IsFree(string path)
    {
        IReadOnlyList<SceneEntity> entities = _scene.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            string file = ReadFile(entities[index].Entry[Kind] as JsonObject);
            if (ResourcePath.Comparer.Equals(file, path))
            {
                return false;
            }
        }

        try
        {
            Coat paint = Read(path);
            return paint.Count == 0;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    // Its size in the world, which its cells are counted by.
    private Vector3 FindSize(SceneEntity thing)
    {
        Entity entity = FindEntity(thing);
        if (entity.IsNone)
        {
            return Vector3.One;
        }

        Matrix4x4 world = Game.Transforms.GetWorld(entity);
        Vector3 right = new Vector3(world.M11, world.M12, world.M13);
        Vector3 up = new Vector3(world.M21, world.M22, world.M23);
        Vector3 forward = new Vector3(world.M31, world.M32, world.M33);
        Vector3 size = new Vector3(right.Length(), up.Length(), forward.Length());
        bool isWhole = size.X > 0 && size.Y > 0 && size.Z > 0;
        return isWhole ? size : Vector3.One;
    }

    private Coat Read(string path)
    {
        using Stream stream = Resources.Open(path);
        return Coat.Read(stream);
    }

    private byte[] ReadBytes(string path)
    {
        using Stream stream = Resources.Open(path);
        using MemoryStream held = new MemoryStream();
        stream.CopyTo(held);
        return held.ToArray();
    }

    private void Lay(string path, Coat coat)
    {
        FollowScene();
        byte[] contents = Write(coat);
        _laid.Add(path);
        _aside.Remove(path);
        _scene.ShowFile(path, contents);
        if (_content is not null)
        {
            _content.Keep(path, contents);
        }
    }

    // Paint nothing in the scene wears has nothing to save; the game keeps its files, so a redo finds them.
    private void FollowHistory()
    {
        FollowScene();
        if (_content is null || _laid.Count == 0)
        {
            return;
        }

        HashSet<string> worn = new HashSet<string>(ResourcePath.Comparer);
        IReadOnlyList<SceneEntity> entities = _scene.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            string file = ReadFile(entities[index].Entry[Kind] as JsonObject);
            worn.Add(file);
        }

        foreach (string path in _laid)
        {
            byte[]? waiting;
            if (!worn.Contains(path) && _content.IsUnsaved(path))
            {
                _aside[path] = _content.Read(path);
                _content.Release(path);
            }
            else if (worn.Contains(path) && _aside.Remove(path, out waiting))
            {
                _content.Keep(path, waiting);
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

    // The editor's content went back to what the disk has: so does the paint, with the scene that wears it.
    private void TakeBack(string fullPath)
    {
        string path = Path.GetRelativePath(_content!.RootDirectory, fullPath).Replace('\\', '/');
        if (!path.EndsWith(Coat.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        byte[] contents = File.Exists(fullPath) ? File.ReadAllBytes(fullPath) : Write(new Coat());
        _scene.ShowFile(path, contents);
        _scene.ShowAgain();
    }
}
