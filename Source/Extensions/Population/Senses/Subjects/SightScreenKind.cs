using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Senses.Subjects;

/// <summary>
/// What dims a look in scene files: <c>"sightScreen": { "size": [1.2, 1.2, 0.1], "passes": 0.3 }</c>, a box about the entity and the
/// share of a look it lets through.
/// </summary>
internal sealed class SightScreenKind : ComponentKind
{
    public const string Key = "sightScreen";

    private readonly SightScreens _screens;

    public SightScreenKind(SightScreens screens)
        : base(Key, 52)
    {
        BelongsToWorld = true;
        _screens = screens;
        SetRange("size", 0.01, 100);
        SetRange("passes", 0, 1);
        SetDefaults("{ \"size\": [1, 1, 0.1], \"passes\": 0.5 }");
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            Vector3 size = fields.Vector("size"u8, new Vector3(1, 1, 0.1f));
            float passes = fields.Number("passes"u8, 0.5f);
            _screens.Add(entities[i], size, passes);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        Vector3 size;
        float passes;
        _screens.Get(entity, out size, out passes);
        writer.WriteStartObject();
        FieldWriter.Vector(writer, "size"u8, size);
        writer.WriteNumber("passes", passes);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _screens.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _screens.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            _screens.Remove(destroyed[i]);
        }
    }
}
