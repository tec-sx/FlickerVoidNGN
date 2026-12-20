using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Scenes;

/// <summary>
/// Where the editor shows an entity: its own place, or for a camera where the game shows it from, the end of its boom or where a
/// follow or a rail put it. A boom's entity is the arm's origin, moved by the gizmo as any entity; the camera at the arm's end has a
/// turn of its own, <c>cameraRotation</c>, which a second gizmo turns.
/// </summary>
public static class ScenePlacement
{
    public const string BoomKey = "boom";

    public const string CameraRotationKey = "cameraRotation";

    /// <summary>The entity's place as shown: where the game shows a camera on a boom, follow or rail from, else its own.</summary>
    public static Transform GetShown(EditorScene world, Entity entity)
    {
        Transform transform = world.GetWorldTransform(entity);
        Vector3 position;
        Quaternion rotation;
        if (world.HasComponent(entity, BoomKey))
        {
            if (world.View.TryGetCameraPose(entity.Id, out position, out rotation))
            {
                transform.Position = position;
                transform.Rotation = rotation;
            }

            return transform;
        }

        bool placed = world.HasComponent(entity, "follow") || world.HasComponent(entity, "cameraRail") || world.View.IsPlacedByGame(entity.Id);
        if (placed && world.View.TryGetWorld(entity.Id, out position, out rotation))
        {
            transform.Position = position;
            transform.Rotation = rotation;
        }

        return transform;
    }

    /// <summary>The camera at the end of the entity's boom, as the game shows it; false for an entity on no boom.</summary>
    public static bool TryGetArmEnd(EditorScene world, Entity entity, out Transform end)
    {
        end = Transform.Identity;
        Vector3 position;
        Quaternion rotation;
        if (!world.HasComponent(entity, BoomKey) || !world.View.TryGetCameraPose(entity.Id, out position, out rotation))
        {
            return false;
        }

        end.Position = position;
        end.Rotation = rotation;
        return true;
    }

    public const string LengthKey = "length";

    /// <summary>How long the boom's arm is in the file; the game's default when it names none.</summary>
    public const float DefaultLength = 4;

    /// <summary>The way from the camera at the arm's end back to the arm's origin, as the game shows it.</summary>
    public static Vector3 GetTowardOrigin(EditorScene world, Entity entity, in Transform end)
    {
        Quaternion own = GetCameraRotation(world, entity);
        Quaternion undone = Quaternion.Inverse(own);
        Quaternion arm = end.Rotation * undone;
        Vector3 along = Vector3.Transform(Vector3.UnitZ, arm);
        return -along;
    }

    public static float GetArmLength(EditorScene world, Entity entity)
    {
        return world.ReadNumber(entity, BoomKey, LengthKey, DefaultLength);
    }

    /// <summary>Writes the arm's length into its boom, as one undoable edit.</summary>
    public static void SetArmLength(EditorScene world, Entity entity, float length)
    {
        JsonObject? held = world.GetComponent(entity, BoomKey) as JsonObject;
        if (held is null)
        {
            return;
        }

        JsonObject boom = (JsonObject)held.DeepClone();
        double rounded = Round(length);
        boom[LengthKey] = rounded;
        world.SetComponent(entity, BoomKey, boom);
    }

    /// <summary>The camera's own turn at its boom's end, as the file holds it.</summary>
    public static Quaternion GetCameraRotation(EditorScene world, Entity entity)
    {
        JsonObject? boom = world.GetComponent(entity, BoomKey) as JsonObject;
        if (boom is null)
        {
            return Quaternion.Identity;
        }

        JsonArray? array = boom[CameraRotationKey] as JsonArray;
        if (array is null || array.Count < 4)
        {
            return Quaternion.Identity;
        }

        float x = ReadFloat(array[0]);
        float y = ReadFloat(array[1]);
        float z = ReadFloat(array[2]);
        float w = ReadFloat(array[3]);
        Quaternion rotation = new Quaternion(x, y, z, w);
        return Quaternion.Normalize(rotation);
    }

    /// <summary>Writes the camera's own turn into its boom, as one undoable edit.</summary>
    public static void SetCameraRotation(EditorScene world, Entity entity, Quaternion rotation)
    {
        JsonObject? held = world.GetComponent(entity, BoomKey) as JsonObject;
        if (held is null)
        {
            return;
        }

        JsonObject boom = (JsonObject)held.DeepClone();
        Quaternion turn = Quaternion.Normalize(rotation);
        JsonArray written = new JsonArray();
        written.Add((JsonNode)Round(turn.X));
        written.Add((JsonNode)Round(turn.Y));
        written.Add((JsonNode)Round(turn.Z));
        written.Add((JsonNode)Round(turn.W));
        boom[CameraRotationKey] = written;
        world.SetComponent(entity, BoomKey, boom);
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
        double rounded = Math.Round(value, 6);
        return rounded;
    }
}
