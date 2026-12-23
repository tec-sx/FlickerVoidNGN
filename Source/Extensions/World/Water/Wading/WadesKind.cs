using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Water.Wading;

/// <summary>A mover that knows water, in scene files: <c>"wades": { "floatDepth": 1.25, "swims": true }</c>.</summary>
internal sealed class WadesKind : ComponentKind
{
    public const string Key = "wades";

    private const float DefaultDepth = 1.25f;

    private readonly WadeTable _wades;

    public WadesKind(WadeTable wades)
        : base(Key, 5)
    {
        BelongsToWorld = true;
        SetRange("floatDepth", 0.2, 5);
        SetDefaults("{ \"floatDepth\": 1.25, \"swims\": true }");
        _wades = wades;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            float depth = fields.Number("floatDepth"u8, DefaultDepth, 0.2f, 5);
            bool swims = fields.Switch("swims"u8, true);
            _wades.Add(entities[i], depth, swims);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteNumber("floatDepth", _wades.GetFloatDepth(entity));
        writer.WriteBoolean("swims", _wades.Swims(entity));
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _wades.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _wades.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _wades.RemoveDestroyed(destroyed);
    }
}
