using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Foliage;

/// <summary>
/// Plants painted by the editor's brush, in scene files: <c>"foliageField": { "file": "Scenes/Meadow.Foliage.slfield", "palette": [ { "plant":
/// "Foliage/Grass.slfoliage", "spacing": 0.35, "slope": [0, 40] } ] }</c>. The palette's entries are a scatter's, by which the brush lays;
/// the file says where each plant stands. It is in the world's place wherever its entity is.
/// </summary>
internal sealed class FoliageFieldKind : ComponentKind
{
    public const string Key = "foliageField";

    /// <summary>As many as a copy's number of its entry can tell apart.</summary>
    private const int MostEntries = 255;

    private readonly FoliageTable _table;
    private readonly ResourceManager _resources;

    public FoliageFieldKind(FoliageTable table, ResourceManager resources)
        : base(Key, 62)
    {
        BelongsToWorld = true;
        SetFiles("file", new string[] { FoliageField.Extension });
        SetStart("{ \"file\": \"\", \"palette\": [] }");
        Exclude(FoliageKind.Key);
        Exclude(FoliageScatterKind.Key);
        _table = table;
        _resources = resources;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            PlantRule[] palette = PlantRule.ReadList(fields, "palette"u8, MostEntries, context, i);
            string path = fields.Text("file"u8, string.Empty);
            FoliageField field = new FoliageField();
            if (path.Length > 0 && _resources.Exists(path))
            {
                string? problem;
                byte[] bytes = ReadBytes(path);
                field = FoliageField.Read(bytes, out problem);
                if (problem is not null)
                {
                    context.Problem(i, path + " " + problem + ".");
                }
            }
            else if (path.Length > 0)
            {
                context.Problem(i, path + " can't be found, so nothing painted stands there.");
            }

            field.Path = path;
            ref FoliageSource source = ref _table.Sources.Add(entities[i]);
            source = default;
            source.Rules = palette;
            source.Field = field;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ref FoliageSource source = ref _table.Sources.Get(entity);
        writer.WriteStartObject();
        writer.WriteString("file", source.Field!.Path);
        PlantRule.WriteList(writer, "palette", source.Rules);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        int row;
        return _table.Sources.TryGetRow(entity, out row) && _table.Sources.Rows[row].Field is not null;
    }

    public override void Remove(Entity entity)
    {
        _table.RemoveSource(entity);
    }

    // The foliage kind forgets destroyed entities for all three.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }

    private byte[] ReadBytes(string path)
    {
        using Stream stream = _resources.Open(path);
        using MemoryStream held = new MemoryStream();
        stream.CopyTo(held);
        return held.ToArray();
    }
}
