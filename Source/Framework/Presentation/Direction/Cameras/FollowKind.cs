using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// Followers in scene files: <c>"follow": { "target": "&lt;id&gt;", "offset": [0, 5, 10], "inTargetSpace": false, "settle": 0.4,
/// "maxLag": 3, "look": "target", "lookOffset": [0, 1, 0], "turnSettle": 0.2 }</c>, each value left out for its default (no
/// target waits for one set in code; <c>look</c> is <c>none</c>, <c>target</c> or <c>withTarget</c>).
/// </summary>
internal sealed class FollowKind : ComponentKind
{
    public const string Key = "follow";

    private readonly FollowTable _follows;
    private readonly EntityNames _names;

    public FollowKind(FollowTable follows, EntityNames names)
        : base(Key, 61)
    {
        SetEntity("target");
        SetDefaults("{ \"target\": \"\", \"offset\": [0, 0, 0], \"inTargetSpace\": false, \"settle\": 0, \"maxLag\": 0, \"look\": \"none\", \"lookOffset\": [0, 0, 0], \"turnSettle\": 0 }");
        SetChoices("look", new string[] { "none", "target", "withTarget" });
        _follows = follows;
        _names = names;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its follow is not an object.");
                continue;
            }

            bool missing;
            Entity target = DirectionReading.ReadEntity(row, "target"u8, context, i, Key, out missing);
            if (missing)
            {
                continue;
            }

            FollowDescription description = FollowDescription.Of(target);
            description.Offset = DirectionReading.ReadVector(row, "offset"u8, description.Offset);
            description.InTargetSpace = DirectionReading.ReadSwitch(row, "inTargetSpace"u8, false);
            description.Settle = DirectionReading.ReadNumber(row, "settle"u8, 0, 0, float.MaxValue);
            description.MaxLag = DirectionReading.ReadNumber(row, "maxLag"u8, 0, 0, float.MaxValue);
            description.LookOffset = DirectionReading.ReadVector(row, "lookOffset"u8, description.LookOffset);
            description.TurnSettle = DirectionReading.ReadNumber(row, "turnSettle"u8, 0, 0, float.MaxValue);
            string look = DirectionReading.ReadText(row, "look"u8, "none");
            if (string.Equals(look, "target", StringComparison.OrdinalIgnoreCase))
            {
                description.Look = FollowLookType.AtTarget;
            }
            else if (string.Equals(look, "withTarget", StringComparison.OrdinalIgnoreCase))
            {
                description.Look = FollowLookType.WithTarget;
            }
            else if (!string.Equals(look, "none", StringComparison.OrdinalIgnoreCase))
            {
                context.Problem(i, "its follow looks " + look + ", not none, target or withTarget, so it keeps its turn.");
            }

            _follows.Add(entities[i], in description);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ref readonly FollowDescription description = ref _follows.GetDescription(entity);
        writer.WriteStartObject();
        DirectionReading.WriteEntity(writer, "target", description.Target, _names);
        if (description.Offset != default)
        {
            DirectionReading.WriteVector(writer, "offset", description.Offset);
        }

        if (description.InTargetSpace)
        {
            writer.WriteBoolean("inTargetSpace", true);
        }

        if (description.Settle != 0)
        {
            writer.WriteNumber("settle", description.Settle);
        }

        if (description.MaxLag != 0)
        {
            writer.WriteNumber("maxLag", description.MaxLag);
        }

        if (description.Look == FollowLookType.AtTarget)
        {
            writer.WriteString("look", "target");
        }
        else if (description.Look == FollowLookType.WithTarget)
        {
            writer.WriteString("look", "withTarget");
        }

        if (description.LookOffset != default)
        {
            DirectionReading.WriteVector(writer, "lookOffset", description.LookOffset);
        }

        if (description.TurnSettle != 0)
        {
            writer.WriteNumber("turnSettle", description.TurnSettle);
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _follows.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _follows.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _follows.RemoveDestroyed(destroyed);
    }
}
