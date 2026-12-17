using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Scenes;

/// <summary>
/// Where the editor shows an entity and what its gizmo moves: an entity's own place, or for a camera that a boom, follow or rail
/// places, where the game put it; a boomed camera's gizmo stands on the boom's pivot and moves its offset and turns its yaw and pitch.
/// </summary>
public static class ScenePlacement
{
    public const string BoomKey = "boom";

    private const float Degrees = 180 / MathF.PI;

    /// <summary>The entity's place as shown: where the game placed a camera on a boom, follow or rail, else its own.</summary>
    public static Transform GetShown(EditorScene world, Entity entity)
    {
        Transform transform = world.GetWorldTransform(entity);
        bool placed = world.HasComponent(entity, BoomKey) || world.HasComponent(entity, "follow") || world.HasComponent(entity, "cameraRail");
        Vector3 position;
        Quaternion rotation;
        if (placed && world.View.TryGetWorld(entity.Id, out position, out rotation))
        {
            transform.Position = position;
            transform.Rotation = rotation;
        }

        return transform;
    }

    /// <summary>The boom's pivot, its target's place plus its offset; false for an entity on no boom with a target in the scene.</summary>
    public static bool TryGetPivot(EditorScene world, Entity entity, out Vector3 pivot)
    {
        pivot = Vector3.Zero;
        JsonObject? boom = world.GetComponent(entity, BoomKey) as JsonObject;
        if (boom is null)
        {
            return false;
        }

        string? targetId = null;
        JsonNode? targetNode = boom["target"];
        if (targetNode is not null)
        {
            targetId = targetNode.GetValue<string>();
        }

        if (targetId is null)
        {
            return false;
        }

        Entity? target = world.FindById(targetId);
        if (target is null)
        {
            return false;
        }

        Transform targetPlace = world.GetWorldTransform(target);
        Vector3 offset = ReadOffset(boom);
        pivot = targetPlace.Position + offset;
        return true;
    }

    /// <summary>What the gizmo stands on: a boomed camera's pivot turned as its arm, else the entity's own place.</summary>
    public static Transform GetHandle(EditorScene world, Entity entity)
    {
        Vector3 pivot;
        if (!TryGetPivot(world, entity, out pivot))
        {
            return world.GetWorldTransform(entity);
        }

        float yaw = world.ReadNumber(entity, BoomKey, "yaw", 0);
        float pitch = world.ReadNumber(entity, BoomKey, "pitch", 20);
        Transform handle = Transform.Identity;
        handle.Position = pivot;
        handle.Rotation = Aim.FromYawPitch(yaw, pitch);
        return handle;
    }

    /// <summary>Puts what the gizmo moved back: a boomed camera's offset, yaw and pitch, else the entity's own place.</summary>
    public static void SetHandle(EditorScene world, Entity entity, in Transform handle)
    {
        Vector3 pivot;
        JsonObject? held = world.GetComponent(entity, BoomKey) as JsonObject;
        if (held is null || !TryGetPivot(world, entity, out pivot))
        {
            world.SetWorldTransform(entity, in handle);
            return;
        }

        JsonObject boom = (JsonObject)held.DeepClone();
        Vector3 offset = ReadOffset(boom) + (handle.Position - pivot);
        JsonArray written = new JsonArray();
        written.Add((JsonNode)Round(offset.X));
        written.Add((JsonNode)Round(offset.Y));
        written.Add((JsonNode)Round(offset.Z));
        boom["offset"] = written;
        Vector3 arm = Vector3.Transform(Vector3.UnitZ, handle.Rotation);
        float yaw = MathF.Atan2(arm.X, arm.Z) * Degrees;
        float pitch = MathF.Asin(Math.Clamp(arm.Y, -1f, 1f)) * Degrees;
        boom["yaw"] = Round(yaw);
        boom["pitch"] = Round(pitch);
        world.SetComponent(entity, BoomKey, boom);
    }

    private static Vector3 ReadOffset(JsonObject boom)
    {
        JsonArray? array = boom["offset"] as JsonArray;
        if (array is null || array.Count < 3)
        {
            return Vector3.Zero;
        }

        float x = ReadFloat(array[0]);
        float y = ReadFloat(array[1]);
        float z = ReadFloat(array[2]);
        return new Vector3(x, y, z);
    }

    private static float ReadFloat(JsonNode? node)
    {
        if (node is null)
        {
            return 0;
        }

        double value = node.GetValue<double>();
        return (float)value;
    }

    private static double Round(float value)
    {
        double rounded = Math.Round(value, 4);
        return rounded;
    }
}
