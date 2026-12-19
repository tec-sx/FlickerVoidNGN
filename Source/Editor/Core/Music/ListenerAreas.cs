using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Music;

/// <summary>
/// The music areas of a scene (<c>trigger</c> entities whose kind is under <c>Music</c>, asking for that kind), the listener that
/// activates them, and where to stand it in an area.
/// </summary>
public static class ListenerAreas
{
    /// <summary>The tag every music area's kind is under.</summary>
    public const string AreaRoot = "Music";

    public const string TriggerKey = "trigger";

    /// <summary>Whether the entity is a music area.</summary>
    public static bool IsMusicArea(Entity entity)
    {
        string kind = ReadText(entity, "kind");
        return kind.StartsWith(AreaRoot + ".", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The tag a music area asks the music for, its kind; empty when the entity is no music area.</summary>
    public static string GetAsk(Entity entity)
    {
        if (!IsMusicArea(entity))
        {
            return string.Empty;
        }

        return ReadText(entity, "kind");
    }

    /// <summary>The music areas of the scene, in order.</summary>
    public static List<Entity> FindAreas(EditorScene scene)
    {
        List<Entity> areas = new List<Entity>();
        IReadOnlyList<Entity> entities = scene.Entities;
        for (int i = 0; i < entities.Count; i++)
        {
            if (IsMusicArea(entities[i]))
            {
                areas.Add(entities[i]);
            }
        }

        return areas;
    }

    /// <summary>The scene's listener: the first entity holding the tag a music area is activated by; null when none is.</summary>
    public static Entity? FindListener(EditorScene scene)
    {
        List<Entity> areas = FindAreas(scene);
        IReadOnlyList<Entity> entities = scene.Entities;
        for (int a = 0; a < areas.Count; a++)
        {
            string role = ReadText(areas[a], "activatedBy");
            if (role.Length == 0)
            {
                continue;
            }

            for (int i = 0; i < entities.Count; i++)
            {
                if (HasTag(entities[i], role))
                {
                    return entities[i];
                }
            }
        }

        return null;
    }

    /// <summary>The tags the music areas holding the listener ask for, once each and in order; none without a listener.</summary>
    public static IReadOnlyList<string> FindAsks(EditorScene scene)
    {
        Entity? listener = FindListener(scene);
        if (listener is null)
        {
            return Array.Empty<string>();
        }

        Vector3 position = scene.GetWorldTransform(listener).Position;
        SortedSet<string> asks = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        List<Entity> areas = FindAreas(scene);
        for (int i = 0; i < areas.Count; i++)
        {
            if (Holds(scene, areas[i], position))
            {
                asks.Add(GetAsk(areas[i]));
            }
        }

        string[] found = new string[asks.Count];
        asks.CopyTo(found);
        return found;
    }

    /// <summary>Whether a point is inside an area's box.</summary>
    public static bool Holds(EditorScene scene, Entity area, Vector3 point)
    {
        Transform world = scene.GetWorldTransform(area);
        Vector3 half = ReadHalfSize(area);
        Quaternion inverse = Quaternion.Inverse(world.Rotation);
        Vector3 local = Vector3.Transform(point - world.Position, inverse);
        Vector3 scaled = half * world.Scale;
        return MathF.Abs(local.X) <= scaled.X && MathF.Abs(local.Y) <= scaled.Y && MathF.Abs(local.Z) <= scaled.Z;
    }

    /// <summary>The middle of an area's floor, where the listener stands to be in it.</summary>
    public static Vector3 FindStandingPoint(EditorScene scene, Entity area)
    {
        Transform world = scene.GetWorldTransform(area);
        Vector3 half = ReadHalfSize(area);
        Vector3 floor = new Vector3(0, -half.Y * world.Scale.Y, 0);
        Vector3 turned = Vector3.Transform(floor, world.Rotation);
        return world.Position + turned;
    }

    /// <summary>The middle of an area's top, where its name chip hangs.</summary>
    public static Vector3 FindTop(EditorScene scene, Entity area)
    {
        Transform world = scene.GetWorldTransform(area);
        Vector3 half = ReadHalfSize(area);
        Vector3 top = new Vector3(0, half.Y * world.Scale.Y, 0);
        Vector3 turned = Vector3.Transform(top, world.Rotation);
        return world.Position + turned;
    }

    /// <summary>The entry of a new music area at a point: a box the listener's role activates.</summary>
    public static JsonObject CreateArea(string name, Vector3 point, string role)
    {
        JsonObject entry = new JsonObject();
        entry["name"] = name;
        JsonObject transform = new JsonObject();
        transform["position"] = new JsonArray(point.X, point.Y, point.Z);
        entry["transform"] = transform;
        JsonObject shape = new JsonObject();
        shape["box"] = new JsonArray(3f, 1.5f, 3f);
        JsonObject trigger = new JsonObject();
        trigger["kind"] = AreaRoot + ".Area";
        if (role.Length > 0)
        {
            trigger["activatedBy"] = role;
        }

        trigger["shape"] = shape;
        entry[TriggerKey] = trigger;
        return entry;
    }

    /// <summary>Half the area's box: its volume's, else its trigger's own.</summary>
    public static Vector3 ReadHalfSize(Entity area)
    {
        JsonObject? volume = area.Entry["volume"] as JsonObject;
        JsonArray? size = null;
        if (volume is not null)
        {
            size = volume["size"] as JsonArray;
        }

        if (size is not null && size.Count == 3)
        {
            float width = ReadNumber(size[0]);
            float height = ReadNumber(size[1]);
            float depth = ReadNumber(size[2]);
            return new Vector3(width / 2, height / 2, depth / 2);
        }

        JsonObject? trigger = area.Entry[TriggerKey] as JsonObject;
        JsonObject? shape = null;
        if (trigger is not null)
        {
            shape = trigger["shape"] as JsonObject;
        }

        JsonArray? box = null;
        if (shape is not null)
        {
            box = shape["box"] as JsonArray;
        }

        if (box is null || box.Count != 3)
        {
            return new Vector3(0.5f, 0.5f, 0.5f);
        }

        float x = ReadNumber(box[0]);
        float y = ReadNumber(box[1]);
        float z = ReadNumber(box[2]);
        return new Vector3(x, y, z);
    }

    private static float ReadNumber(JsonNode? node)
    {
        JsonValue? value = node as JsonValue;
        double number;
        if (value is not null && value.TryGetValue(out number))
        {
            return (float)number;
        }

        return 0.5f;
    }

    private static string ReadText(Entity entity, string key)
    {
        JsonObject? trigger = entity.Entry[TriggerKey] as JsonObject;
        if (trigger is null)
        {
            return string.Empty;
        }

        JsonValue? value = trigger[key] as JsonValue;
        string? text;
        if (value is null || !value.TryGetValue(out text) || text is null)
        {
            return string.Empty;
        }

        return text;
    }

    private static bool HasTag(Entity entity, string tag)
    {
        JsonArray? tags = entity.Entry["tags"] as JsonArray;
        if (tags is null)
        {
            return false;
        }

        for (int i = 0; i < tags.Count; i++)
        {
            JsonValue? value = tags[i] as JsonValue;
            string? text;
            if (value is null || !value.TryGetValue(out text) || text is null)
            {
                continue;
            }

            if (string.Equals(text, tag, StringComparison.OrdinalIgnoreCase) || text.StartsWith(tag + ".", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
