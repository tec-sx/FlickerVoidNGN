using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Senses.Hearing;

/// <summary>
/// What drowns other sounds in scene files, such as a band or a mill's wheel: <c>"soundMask": { "loudness": 0.8, "range": 10,
/// "whilePlaying": true }</c>, the share of hearing it takes right beside it and how far it reaches.
/// </summary>
internal sealed class SoundMaskKind : ComponentKind
{
    public const string Key = "soundMask";

    private readonly SoundGraph _sounds;

    public SoundMaskKind(SoundGraph sounds)
        : base(Key, 52)
    {
        BelongsToWorld = true;
        _sounds = sounds;
        SetRange("loudness", 0, 1);
        SetRange("range", 0.5, 200);
        SetDefaults("{ \"loudness\": 0.5, \"range\": 8, \"whilePlaying\": false }");
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            float loudness = fields.Number("loudness"u8, 0.5f);
            float range = fields.Number("range"u8, 8);
            bool whilePlaying = fields.Switch("whilePlaying"u8, false);
            if (!_sounds.AddMask(entities[i], loudness, range, whilePlaying))
            {
                fields.TellWhole("is one more than the " + SoundGraph.MostMasks + " there may be, so it is left out.");
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        SoundMask mask = _sounds.GetMask(entity);
        writer.WriteStartObject();
        writer.WriteNumber("loudness", mask.Loudness);
        writer.WriteNumber("range", mask.Range);
        writer.WriteBoolean("whilePlaying", mask.WhilePlaying);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _sounds.HasMask(entity);
    }

    public override void Remove(Entity entity)
    {
        _sounds.RemoveMask(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            _sounds.RemoveMask(destroyed[i]);
        }
    }
}
