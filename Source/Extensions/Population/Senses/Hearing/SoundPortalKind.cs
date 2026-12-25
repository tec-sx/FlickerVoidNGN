using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Senses.Hearing;

/// <summary>
/// The ways sound takes between rooms in scene files: <c>"soundPortal": { "size": [1, 2.1], "closedLoss": 8, "open": 0, "leaf":
/// "00000000000000a5" }</c>, facing along the entity's Z, the leaf the id of the door in it. Saves keep how open the game set one.
/// </summary>
internal sealed class SoundPortalKind : ComponentKind
{
    public const string Key = "soundPortal";

    private readonly SoundGraph _sounds;

    public SoundPortalKind(SoundGraph sounds)
        : base(Key, 52)
    {
        BelongsToWorld = true;
        _sounds = sounds;
        SetRange("size", 0.1, 50);
        SetRange("closedLoss", 0, 100);
        SetRange("open", 0, 1);
        SetEntity("leaf");
        SetDefaults("{ \"size\": [1, 2.1], \"closedLoss\": 8, \"open\": 1, \"leaf\": \"\" }");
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
        Span<float> size = stackalloc float[2];
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            size[0] = 1;
            size[1] = 2.1f;
            fields.Numbers("size"u8, size);
            SoundPortalDescription description = new SoundPortalDescription();
            description.Size = new Vector2(size[0], size[1]);
            description.ClosedLoss = fields.Number("closedLoss"u8, 8);
            description.Open = fields.Number("open"u8, 1);
            description.Leaf = fields.Id("leaf"u8);
            if (!_sounds.AddPortal(entities[i], in description))
            {
                fields.TellWhole("is one more than the " + SoundGraph.MostPortals + " there may be, so it is left out.");
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        SoundPortalDescription description = _sounds.GetPortal(entity);
        writer.WriteStartObject();
        writer.WriteStartArray("size");
        writer.WriteNumberValue(description.Size.X);
        writer.WriteNumberValue(description.Size.Y);
        writer.WriteEndArray();
        writer.WriteNumber("closedLoss", description.ClosedLoss);
        writer.WriteNumber("open", description.Open);
        if (!description.Leaf.IsNone)
        {
            writer.WriteString("leaf", description.Leaf.ToString());
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _sounds.HasPortal(entity);
    }

    public override void Remove(Entity entity)
    {
        _sounds.RemovePortal(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            _sounds.RemovePortal(destroyed[i]);
        }
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            if (_sounds.HasPortal(entities[i]) && _sounds.WasSet(entities[i]))
            {
                writer.Write(names.GetId(entities[i]));
                writer.Write(_sounds.GetPortal(entities[i]).Open);
            }
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            float open = reader.ReadNumber();
            Entity portal = names.Find(id);
            if (!portal.IsNone)
            {
                _sounds.SetOpen(portal, open);
            }
        }
    }
}
