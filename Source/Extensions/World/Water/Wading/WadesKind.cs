using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Water.Wading;

/// <summary>A mover that knows water, in scene files: <c>"wades": { "floatDepth": 1.25, "swims": true }</c>.</summary>
internal sealed class WadesKind : ComponentKind
{
    public const string Key = "wades";

    private const float DefaultDepth = 1.25f;

    private readonly WadeTable _wades;
    private readonly MoverTable _movers;

    // Read after the movers.
    public WadesKind(WadeTable wades, MoverTable movers)
        : base(Key, 21)
    {
        BelongsToWorld = true;
        SetRange("floatDepth", 0.2, 5);
        SetDefaults("{ \"floatDepth\": 1.25, \"swims\": true }");
        _wades = wades;
        _movers = movers;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            float depth = fields.Number("floatDepth"u8, DefaultDepth, 0.2f, 5);
            bool swims = fields.Switch("swims"u8, true);
            if (!_movers.Has(entities[i]))
            {
                fields.TellWhole("needs a mover beside it: what does not walk does not wade.");
            }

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
