using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// Emitters in scene files: <c>"soundEmitter": { "sound": "Sounds/Hum.slsound", "playing": true, "volume": 1 }</c>, the last two
/// left out for their defaults. Saves keep whether an emitter plays and how loud, once either changed since it was read.
/// </summary>
internal sealed class SoundEmitterKind : ComponentKind
{
    public const string Key = "soundEmitter";

    private readonly EmitterTable _emitters;

    public SoundEmitterKind(EmitterTable emitters)
        : base(Key, 50)
    {
        _emitters = emitters;
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its soundEmitter is not an object.");
                continue;
            }

            string sound = AudioReading.ReadText(row, "sound"u8, "");
            if (sound.Length == 0)
            {
                context.Problem(i, "its soundEmitter names no sound.");
                continue;
            }

            Entity entity = entities[i];
            _emitters.Add(entity, sound, AudioReading.ReadSwitch(row, "playing"u8, true));
            float volume = AudioReading.ReadNumber(row, "volume"u8, 1);
            if (volume != 1)
            {
                _emitters.SetVolume(entity, volume);
            }

            _emitters.ClearChanged(entity);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteString("sound", _emitters.GetSound(entity));
        if (!_emitters.IsPlaying(entity))
        {
            writer.WriteBoolean("playing", false);
        }

        float volume = _emitters.GetVolume(entity);
        if (volume != 1)
        {
            writer.WriteNumber("volume", volume);
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _emitters.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _emitters.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _emitters.RemoveDestroyed(destroyed);
    }

    public override void Activate(ReadOnlySpan<Entity> entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            _emitters.Activate(entities[i]);
        }
    }

    public override void Deactivate(ReadOnlySpan<Entity> entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            _emitters.Deactivate(entities[i]);
        }
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!_emitters.Has(entity) || !_emitters.WasChanged(entity))
            {
                continue;
            }

            writer.Write(names.GetId(entity));
            writer.Write(_emitters.IsPlaying(entity));
            writer.Write(_emitters.GetVolume(entity));
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            bool playing = reader.ReadBool();
            float volume = reader.ReadNumber();
            Entity entity = names.Find(id);
            if (entity.IsNone || !_emitters.Has(entity))
            {
                continue;
            }

            _emitters.Restore(entity, playing, volume);
        }
    }
}
