using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Extensions.Gameplay.Architect.Plans;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Gameplay.Architect;

/// <summary>
/// Fittings in scene and template files, on a door's or window's root: <c>"fitting": { "width": 1.8, "height": 1.8, "anchor": "free",
/// "lift": 0.2, "corners": [1, 1, 1, 1], "resize": false }</c>, the opening it cuts. Read before buildings, so a building finds the
/// fittings its openings name.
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
            fitting.Width = PlanJson.ReadNumber(row, "width"u8, fitting.Width);
            fitting.Height = PlanJson.ReadNumber(row, "height"u8, fitting.Height);
            fitting.Lift = PlanJson.ReadNumber(row, "lift"u8, 0);
            fitting.Resize = PlanJson.ReadBoolean(row, "resize"u8, false);
            string anchor = PlanJson.ReadText(row, "anchor"u8);
            if (anchor.Length > 0)
            {
                int found = PlanJson.Find(PlanJson.Anchors, anchor);
                if (found < 0)
                {
                    context.Problem(i, "its fitting has the anchor " + anchor + ", not bottom, top or free.");
                    continue;
                }

                fitting.Anchor = (OpeningAnchorType)found;
            }

            JsonElement corners;
            string problem;
            if (row.TryGetProperty("corners"u8, out corners) && !PlanJson.TryReadCorners(corners, fitting.Corners, out problem))
            {
                context.Problem(i, "its fitting" + problem);
                continue;
            }

            if (fitting.Width <= 0 || fitting.Height <= 0)
            {
                context.Problem(i, "its fitting is not wider and higher than zero.");
                continue;
            }

            _fittings[entities[i]] = fitting;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        FittingDescription fitting = _fittings[entity];
        writer.WriteStartObject();
        writer.WriteNumber("width", fitting.Width);
        writer.WriteNumber("height", fitting.Height);
        writer.WriteString("anchor", PlanJson.Anchors[(int)fitting.Anchor]);
        if (fitting.Anchor == OpeningAnchorType.Free)
        {
            writer.WriteNumber("lift", fitting.Lift);
        }

        PlanJson.WriteCorners(writer, fitting.Corners);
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
