using System;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Game;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Scenes;

/// <summary>Reads and writes an entry's <c>transform</c>, and combines places as the game does: scale, then rotation, then position.</summary>
public static class SceneTransforms
{
    public static Transform Read(JsonObject entry)
    {
        Transform transform = Transform.Identity;
        transform.Position = SceneEntity.ReadPosition(entry);
        transform.Rotation = SceneEntity.ReadRotation(entry);
        transform.Scale = SceneEntity.ReadScale(entry);
        return transform;
    }

    /// <summary>Writes the place into the entry, leaving out what is at its default so files stay short.</summary>
    public static void Write(JsonObject entry, in Transform transform)
    {
        JsonObject? existing = entry[SceneEntity.TransformKey] as JsonObject;
        JsonObject written = new JsonObject();
        if (existing is not null)
        {
            foreach (System.Collections.Generic.KeyValuePair<string, JsonNode?> property in existing)
            {
                bool own = string.Equals(property.Key, SceneEntity.PositionKey, StringComparison.Ordinal)
                    || string.Equals(property.Key, SceneEntity.RotationKey, StringComparison.Ordinal)
                    || string.Equals(property.Key, SceneEntity.ScaleKey, StringComparison.Ordinal);
                if (!own && property.Value is not null)
                {
                    written[property.Key] = property.Value.DeepClone();
                }
            }
        }

        written[SceneEntity.PositionKey] = MakeArray(transform.Position.X, transform.Position.Y, transform.Position.Z);
        Quaternion rotation = transform.Rotation;
        if (rotation != Quaternion.Identity)
        {
            JsonArray array = MakeArray(rotation.X, rotation.Y, rotation.Z);
            array.Add(Round(rotation.W));
            written[SceneEntity.RotationKey] = array;
        }

        Vector3 scale = transform.Scale;
        if (scale != Vector3.One)
        {
            if (scale.X == scale.Y && scale.Y == scale.Z)
            {
                written[SceneEntity.ScaleKey] = Round(scale.X);
            }
            else
            {
                written[SceneEntity.ScaleKey] = MakeArray(scale.X, scale.Y, scale.Z);
            }
        }

        entry[SceneEntity.TransformKey] = written;
    }

    /// <summary>The local place put under its parent's place in the world.</summary>
    public static Transform Combine(in Transform local, in Transform parent)
    {
        Transform world;
        world.Scale = local.Scale * parent.Scale;
        world.Rotation = Quaternion.Normalize(parent.Rotation * local.Rotation);
        Vector3 scaled = local.Position * parent.Scale;
        world.Position = Vector3.Transform(scaled, parent.Rotation) + parent.Position;
        return world;
    }

    /// <summary>The place in the world as a place under the parent's place.</summary>
    public static Transform ToLocal(in Transform world, in Transform parent)
    {
        Quaternion inverse = Quaternion.Inverse(parent.Rotation);
        Vector3 parentScale = parent.Scale;
        Transform local;
        Vector3 offset = Vector3.Transform(world.Position - parent.Position, inverse);
        local.Position = Divide(offset, parentScale);
        local.Rotation = Quaternion.Normalize(inverse * world.Rotation);
        local.Scale = Divide(world.Scale, parentScale);
        return local;
    }

    private static Vector3 Divide(Vector3 value, Vector3 by)
    {
        float x = by.X == 0 ? 0 : value.X / by.X;
        float y = by.Y == 0 ? 0 : value.Y / by.Y;
        float z = by.Z == 0 ? 0 : value.Z / by.Z;
        return new Vector3(x, y, z);
    }

    private static JsonArray MakeArray(float x, float y, float z)
    {
        JsonArray array = new JsonArray();
        array.Add(Round(x));
        array.Add(Round(y));
        array.Add(Round(z));
        return array;
    }

    /// <summary>The float as its shortest text reads back, so 1.6 is written 1.6 and not 1.600000023841858.</summary>
    private static double Round(float value)
    {
        string text = value.ToString("R", CultureInfo.InvariantCulture);
        return double.Parse(text, CultureInfo.InvariantCulture);
    }
}
