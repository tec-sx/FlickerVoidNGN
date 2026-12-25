using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Terrain;

/// <summary>
/// The ground in scene files: <c>"terrain": { "file": "Scenes/Mountain.slterrain" }</c>, one a game at a time. Its entity's place is
/// the ground's corner of least x and z, at the ground's height 0. Read before bodies and whatever stands on the ground.
/// </summary>
internal sealed class TerrainKind : ComponentKind
{
    public const string Key = "terrain";

    private readonly TerrainTable _table;
    private readonly List<string> _problems = new List<string>();

    public TerrainKind(TerrainTable table)
        : base(Key, 3)
    {
        BelongsToWorld = true;
        SetFiles("file", new string[] { TerrainHead.Extension });
        SetStart("{ \"file\": \"\" }");
        _table = table;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            string path = fields.Text("file"u8, string.Empty);
            if (_table.StandsAnother(entities[i]))
            {
                context.Problem(i, "there is a ground already, and a world has one, so this one is left out.");
                continue;
            }

            _problems.Clear();
            _table.Load(entities[i], path, _problems);
            for (int p = 0; p < _problems.Count; p++)
            {
                context.Problem(i, _problems[p]);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteString("file", _table.Path);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _table.HasGround && _table.Ground == entity;
    }

    public override void Remove(Entity entity)
    {
        if (Has(entity))
        {
            _table.Unload();
        }
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }
}
