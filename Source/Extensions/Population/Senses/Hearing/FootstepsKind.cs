using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Senses.Hearing;

/// <summary>Whose steps are heard, in scene files: <c>"footsteps": { "stride": 0.75, "sneakLoudness": 0.25, "walkLoudness": 0.5, "runLoudness": 1 }</c>.</summary>
internal sealed class FootstepsKind : ComponentKind
{
    public const string Key = "footsteps";

    private readonly StepTable _steps;

    public FootstepsKind(StepTable steps)
        : base(Key, 21)
    {
        BelongsToWorld = true;
        _steps = steps;
        SetRange("stride", 0.2, 3);
        SetRange("sneakLoudness", 0, 4);
        SetRange("walkLoudness", 0, 4);
        SetRange("runLoudness", 0, 4);
        SetDefaults("{ \"stride\": 0.75, \"sneakLoudness\": 0.25, \"walkLoudness\": 0.5, \"runLoudness\": 1 }");
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            StepDescription description = StepDescription.Default();
            description.Stride = fields.Number("stride"u8, description.Stride);
            description.SneakLoudness = fields.Number("sneakLoudness"u8, description.SneakLoudness);
            description.WalkLoudness = fields.Number("walkLoudness"u8, description.WalkLoudness);
            description.RunLoudness = fields.Number("runLoudness"u8, description.RunLoudness);
            _steps.Add(entities[i], in description);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        StepDescription description = _steps.Get(entity);
        writer.WriteStartObject();
        writer.WriteNumber("stride", description.Stride);
        writer.WriteNumber("sneakLoudness", description.SneakLoudness);
        writer.WriteNumber("walkLoudness", description.WalkLoudness);
        writer.WriteNumber("runLoudness", description.RunLoudness);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _steps.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _steps.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            _steps.Remove(destroyed[i]);
        }
    }
}
