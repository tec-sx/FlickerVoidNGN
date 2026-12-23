using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Foliage;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Landscape;

/// <summary>
/// The open scene's painted plants as the editor keeps them. The game holds them itself; after each stroke their file is laid over the
/// game's own and among the unsaved content, so it is listed, saved and discarded as every other file. The first stroke makes it.
/// </summary>
public sealed class FoliageDocument
{
    /// <summary>The kind the painted plants' entity has a row of, and that of an area filled by rule.</summary>
    public const string FieldKind = "foliageField";
    public const string AreaKind = "foliageScatter";

    private const string EntityName = "Foliage";

    private readonly EditorScene _scene;
    private readonly List<FieldCellEdit> _edits = new List<FieldCellEdit>();
    private UnsavedContent? _content;
    private string? _stroke;

    public FoliageDocument(EditorScene scene)
    {
        _scene = scene;
    }

    /// <summary>The editor's content, where the unsaved file waits; none while a viewport is shown without a window, and nothing is saved then.</summary>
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

    /// <summary>The game's foliage, or null when its modules have none.</summary>
    public FoliageExtension? Extension
    {
        get
        {
            FoliageExtension? extension;
            _scene.Game.Modules.TryGet(out extension);
            return extension;
        }
    }

    /// <summary>The painted plants, or null when none were painted yet.</summary>
    public FoliageField? Field
    {
        get
        {
            FoliageExtension? extension = Extension;
            SceneEntity? entity = FindEntity();
            if (extension is null || entity is null)
            {
                return null;
            }

            _scene.ShowChanges();
            Entity shown;
            string path = ReadPath(entity);
            return extension.Plants.FindField(path, out shown);
        }
    }

    /// <summary>Whether a stroke is in hand.</summary>
    public bool IsOpen
    {
        get { return _stroke is not null; }
    }

    /// <summary>The scene's entity with the painted plants, or null.</summary>
    public SceneEntity? FindEntity()
    {
        IReadOnlyList<SceneEntity> entities = _scene.Entities;
        for (int i = 0; i < entities.Count; i++)
        {
            if (entities[i].Entry[FieldKind] is not null)
            {
                return entities[i];
            }
        }

        return null;
    }

    /// <summary>The rules of an entity's area or palette, in their order.</summary>
    public PlantRule[] GetRules(SceneEntity? entity)
    {
        FoliageExtension? extension = Extension;
        EntityId id;
        if (extension is null || entity is null || !EntityId.TryParse(entity.Id, out id))
        {
            return Array.Empty<PlantRule>();
        }

        _scene.ShowChanges();
        Entity shown = _scene.Game.Names.Find(id);
        return extension.Plants.GetRules(shown).ToArray();
    }

    /// <summary>
    /// Makes the painted plants' palette hold the rules, their numbers in it given back; the first call in a scene makes the file and an
    /// entity for it. Null, and why, when it can't.
    /// </summary>
    public FoliageField? Prepare(ReadOnlySpan<PlantRule> rules, Span<int> entries, out string problem)
    {
        problem = string.Empty;
        SceneEntity? entity = FindEntity();
        List<PlantRule> palette = new List<PlantRule>(GetRules(entity));
        bool isChanged = entity is null;
        for (int i = 0; i < rules.Length; i++)
        {
            int entry = FindEntry(palette, rules[i].Plant);
            if (entry < 0)
            {
                entry = palette.Count;
                palette.Add(rules[i]);
                isChanged = true;
            }
            else if (!palette[entry].Equals(rules[i]))
            {
                palette[entry] = rules[i];
                isChanged = true;
            }

            entries[i] = entry;
        }

        if (!isChanged)
        {
            return Field;
        }

        JsonArray written = Write(palette);
        if (entity is not null)
        {
            JsonObject changed = (JsonObject)entity.Entry[FieldKind]!.DeepClone();
            changed["palette"] = written;
            _scene.SetComponent(entity, FieldKind, changed);
            return Field;
        }

        string? scene = _scene.ScenePath;
        if (scene is null)
        {
            problem = "Open a scene before planting: double-click one in the content browser.";
            return null;
        }

        scene = scene.Replace('\\', '/');
        string path = FindFreePath(scene);
        FoliageField empty = new FoliageField();
        byte[] bytes = empty.Write();
        LayFile(path, bytes);
        JsonObject row = new JsonObject();
        row["file"] = path;
        row["palette"] = written;
        JsonObject made = new JsonObject();
        made["name"] = _scene.MakeName(EntityName);
        made[FieldKind] = row;
        _scene.AddEntity(made);
        return Field;
    }

    /// <summary>The rules as a row of a scene has them.</summary>
    public static JsonArray Write(IReadOnlyList<PlantRule> rules)
    {
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartArray();
            for (int i = 0; i < rules.Count; i++)
            {
                rules[i].Write(writer);
            }

            writer.WriteEndArray();
        }

        stream.Position = 0;
        return (JsonArray)JsonNode.Parse(stream)!;
    }

    /// <summary>Starts a stroke: what it touches is kept until <see cref="End"/> makes one step of it.</summary>
    public void Begin(string name)
    {
        _stroke = name;
        _edits.Clear();
    }

    /// <summary>Keeps the cells within the reach of a place as they are, before a brush changes them.</summary>
    public void Touch(float x, float z, float reach)
    {
        FoliageField? field = Field;
        if (field is null || !IsOpen)
        {
            return;
        }

        int lastColumn = FoliageField.FindCell(x + reach);
        int lastRow = FoliageField.FindCell(z + reach);
        for (int row = FoliageField.FindCell(z - reach); row <= lastRow; row++)
        {
            for (int column = FoliageField.FindCell(x - reach); column <= lastColumn; column++)
            {
                if (!Holds(column, row))
                {
                    FieldCopy[] before = field.Get(column, row).ToArray();
                    _edits.Add(new FieldCellEdit(column, row, before));
                }
            }
        }
    }

    /// <summary>Ends the stroke: what changed is one step of the scene's history, and in the file. True when something did.</summary>
    public bool End()
    {
        FoliageField? field = Field;
        string? name = _stroke;
        _stroke = null;
        if (field is null || name is null)
        {
            return false;
        }

        List<FieldCellEdit> changed = new List<FieldCellEdit>();
        for (int i = 0; i < _edits.Count; i++)
        {
            FieldCellEdit edit = _edits[i];
            ReadOnlySpan<FieldCopy> after = field.Get(edit.Column, edit.Row);
            if (!IsSame(edit.Before, after))
            {
                edit.After = after.ToArray();
                changed.Add(edit);
            }
        }

        _edits.Clear();
        if (changed.Count == 0)
        {
            return false;
        }

        Lay(field);
        FoliageStep step = new FoliageStep(name, this, changed);
        _scene.History.Record(step);
        return true;
    }

    /// <summary>Drops the stroke: what it touched is as it was.</summary>
    public void Cancel()
    {
        if (IsOpen)
        {
            _stroke = null;
            Paste(_edits, false);
            _edits.Clear();
        }
    }

    /// <summary>Gives the cells what they had before their edits or after.</summary>
    internal void Paste(IReadOnlyList<FieldCellEdit> edits, bool after)
    {
        FoliageField? field = Field;
        FoliageExtension? extension = Extension;
        if (field is null || extension is null)
        {
            return;
        }

        for (int i = 0; i < edits.Count; i++)
        {
            FieldCopy[] copies = edits[i].Before;
            if (after)
            {
                copies = edits[i].After;
            }

            field.Set(edits[i].Column, edits[i].Row, copies);
            extension.Plants.MarkPainted(edits[i].Column, edits[i].Row);
        }

        Lay(field);
    }

    /// <summary>Writes the painted plants' file when it has unsaved strokes.</summary>
    public void Save()
    {
        FoliageField? field = Field;
        if (_content is null || field is null || !_content.IsUnsaved(field.Path))
        {
            return;
        }

        _content.Save(field.Path);
    }

    private static int FindEntry(List<PlantRule> palette, string plant)
    {
        for (int i = 0; i < palette.Count; i++)
        {
            if (ResourcePath.Comparer.Equals(palette[i].Plant, plant))
            {
                return i;
            }
        }

        return -1;
    }

    private static string ReadPath(SceneEntity entity)
    {
        JsonNode? file = entity.Entry[FieldKind]!["file"];
        if (file is null)
        {
            return string.Empty;
        }

        return file.GetValue<string>();
    }

    private static bool IsSame(ReadOnlySpan<FieldCopy> before, ReadOnlySpan<FieldCopy> after)
    {
        ReadOnlySpan<byte> first = MemoryMarshal.AsBytes(before);
        ReadOnlySpan<byte> second = MemoryMarshal.AsBytes(after);
        return first.SequenceEqual(second);
    }

    private bool Holds(int column, int row)
    {
        for (int i = 0; i < _edits.Count; i++)
        {
            if (_edits[i].Column == column && _edits[i].Row == row)
            {
                return true;
            }
        }

        return false;
    }

    // Beside the scene's file and named as it is; a file whose entity was taken away keeps its plants, so the next has a number.
    private string FindFreePath(string scene)
    {
        ResourceManager resources = _scene.Game.Engine.Resources;
        string start = Path.ChangeExtension(scene, null) + "." + EntityName;
        string path = start + FoliageField.Extension;
        int number = 2;
        while (resources.Exists(path) && !IsEmpty(resources, path))
        {
            path = start + " " + number + FoliageField.Extension;
            number++;
        }

        return path;
    }

    private static bool IsEmpty(ResourceManager resources, string path)
    {
        using Stream stream = resources.Open(path);
        using MemoryStream held = new MemoryStream();
        stream.CopyTo(held);
        string? problem;
        byte[] bytes = held.ToArray();
        FoliageField field = FoliageField.Read(bytes, out problem);
        return problem is null && field.Count == 0;
    }

    private void Lay(FoliageField field)
    {
        byte[] bytes = field.Write();
        LayFile(field.Path, bytes);
    }

    private void LayFile(string path, byte[] contents)
    {
        _scene.ShowFile(path, contents);
        if (_content is not null)
        {
            _content.Keep(path, contents);
        }
    }

    // The editor's content went back to what the disk has: so do the plants, with the scene that names them.
    private void TakeBack(string fullPath)
    {
        string path = Path.GetRelativePath(_content!.RootDirectory, fullPath).Replace('\\', '/');
        if (!path.EndsWith(FoliageField.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        byte[] contents = Array.Empty<byte>();
        if (File.Exists(fullPath))
        {
            contents = File.ReadAllBytes(fullPath);
        }
        else
        {
            FoliageField empty = new FoliageField();
            contents = empty.Write();
        }

        _scene.ShowFile(path, contents);
        _scene.ShowAgain();
    }
}
