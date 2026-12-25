using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Senses;

/// <summary>What a selected way for sound, a thing that drowns sound and a thing half seen through look like over the scene.</summary>
public static class SensesMarks
{
    private const float ArrowLength = 0.7f;
    private const float ArrowPixels = 5;
    private const float ScreenAlpha = 0.55f;

    private static readonly Vector4 Line = EditorIcons.SelectedColor;

    public static void Draw(OverlayBuilder overlay, EditorScene scene, SceneEntity entity, in Transform place)
    {
        if (scene.HasComponent(entity, "soundPortal"))
        {
            DrawPortal(overlay, ReadSize(scene, entity, "soundPortal", new Vector3(1, 2.1f, 0)), in place);
        }

        if (scene.HasComponent(entity, "soundMask"))
        {
            float range = scene.ReadNumber(entity, "soundMask", "range", 8);
            overlay.AddCircle(place.Position, Vector3.UnitY, range, Line, OverlayLines.Thin, true);
        }

        if (scene.HasComponent(entity, "sightScreen"))
        {
            Vector3 half = ReadSize(scene, entity, "sightScreen", new Vector3(1, 1, 0.1f)) / 2;
            float passes = scene.ReadNumber(entity, "sightScreen", "passes", 0.5f);
            DrawScreen(overlay, half, passes, in place);
        }
    }

    // The opening upright about its middle, with an arrow to either side.
    private static void DrawPortal(OverlayBuilder overlay, Vector3 size, in Transform place)
    {
        Vector3 right = Vector3.Transform(Vector3.UnitX, place.Rotation) * (size.X / 2);
        Vector3 up = Vector3.Transform(Vector3.UnitY, place.Rotation) * (size.Y / 2);
        Vector3 along = Vector3.Transform(Vector3.UnitZ, place.Rotation) * ArrowLength;
        Span<Vector3> corners = stackalloc Vector3[4];
        corners[0] = place.Position - right - up;
        corners[1] = place.Position + right - up;
        corners[2] = place.Position + right + up;
        corners[3] = place.Position - right + up;
        overlay.AddLoop(corners, Line, OverlayLines.Bold);
        overlay.AddLine(place.Position - (along * 0.8f), place.Position + (along * 0.8f), Line, OverlayLines.Bold);
        overlay.AddCone(place.Position + (along * 0.8f), place.Position + along, ArrowPixels, Line);
        overlay.AddCone(place.Position - (along * 0.8f), place.Position - along, ArrowPixels, Line);
    }

    // Its box, its face hatched the denser the less it lets through.
    private static void DrawScreen(OverlayBuilder overlay, Vector3 half, float passes, in Transform place)
    {
        Matrix4x4 world = Matrix4x4.CreateFromQuaternion(place.Rotation) * Matrix4x4.CreateTranslation(place.Position);
        overlay.AddBox(-half, half, in world, Line, OverlayLines.Thin);
        Vector3 across = new Vector3(half.X, 0, 0);
        if (half.Z > half.X)
        {
            across = new Vector3(0, 0, half.Z);
        }

        Vector3 up = new Vector3(0, half.Y, 0);
        Span<Vector3> corners = stackalloc Vector3[4];
        corners[0] = Vector3.Transform(-across - up, world);
        corners[1] = Vector3.Transform(across - up, world);
        corners[2] = Vector3.Transform(across + up, world);
        corners[3] = Vector3.Transform(up - across, world);
        Vector4 color = Line;
        color.W = ScreenAlpha * (1 - passes);
        overlay.AddFill(corners, color, true);
    }

    private static Vector3 ReadSize(EditorScene scene, SceneEntity entity, string kind, Vector3 fallback)
    {
        JsonObject? row = scene.GetComponent(entity, kind) as JsonObject;
        JsonArray? size = null;
        if (row is not null)
        {
            size = row["size"] as JsonArray;
        }

        if (size is null || size.Count < 2)
        {
            return fallback;
        }

        Vector3 read = fallback;
        read.X = ReadPart(size, 0, fallback.X);
        read.Y = ReadPart(size, 1, fallback.Y);
        if (size.Count > 2)
        {
            read.Z = ReadPart(size, 2, fallback.Z);
        }

        return read;
    }

    private static float ReadPart(JsonArray size, int index, float fallback)
    {
        JsonValue? value = size[index] as JsonValue;
        double number;
        if (value is null || !value.TryGetValue(out number))
        {
            return fallback;
        }

        return (float)number;
    }
}
