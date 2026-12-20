using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Extensions.Gameplay.Architect.Plans;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Gameplay.Architect;

/// <summary>
/// Fittings in scene and template files, on a door's or window's root: <c>"fitting": { "width": 1.8, "height": 1.8, "anchor": "free",
/// "lift": 0.2, "corners": [1, 1, 1, 1], "frame": 0.06, "glass": true, "door": { ... }, "resize": false }</c>, the look an opening it is
/// placed in starts with (the plan's opening writes the same keys). Read before buildings, so a building finds the fittings its
/// openings name.
/// </summary>
public sealed class FittingKind : ComponentKind
{
    public const string Key = "fitting";

    private readonly Dictionary<Entity, FittingDescription> _fittings = new Dictionary<Entity, FittingDescription>();

    public FittingKind()
        : base(Key, 7)
    {
        SetChoices("anchor", PlanJson.Anchors);
        SetStart("{ \"width\": 1, \"height\": 2.1, \"anchor\": \"bottom\" }");
        PlacesEntity = true;
    }

    public int Count
    {
        get
        {
            return _fittings.Count;
        }
    }

    public FittingDescription? Find(Entity entity)
    {
        FittingDescription? found;
        if (_fittings.TryGetValue(entity, out found))
        {
            return found;
        }

        return null;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its fitting is not an object.");
                continue;
            }

            FittingDescription fitting = new FittingDescription();
            string problem;
            if (!PlanJson.TryReadLook(row, fitting.Opening, out problem))
            {
                context.Problem(i, "its fitting" + problem);
                continue;
            }

            fitting.Resize = PlanJson.ReadBoolean(row, "resize"u8, false);
            _fittings[entities[i]] = fitting;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        FittingDescription fitting = _fittings[entity];
        writer.WriteStartObject();
        PlanJson.WriteLook(writer, fitting.Opening);
        if (fitting.Resize)
        {
            writer.WriteBoolean("resize", true);
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _fittings.ContainsKey(entity);
    }

    public override void Remove(Entity entity)
    {
        _fittings.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (_fittings.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            _fittings.Remove(destroyed[i]);
        }
    }
}
