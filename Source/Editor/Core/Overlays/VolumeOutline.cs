using System.Numerics;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Core.Overlays;

/// <summary>
/// The outline a volume shows in the viewport, in the entity's own space: its <c>volume</c> row's box or ball, else a trigger's own
/// box or sphere; dashed and thin while it is not selected, so many volumes never hide the scene.
/// </summary>
public readonly struct VolumeOutline
{
    /// <summary>The colour of volumes that are not selected, faint so the scene stays in front.</summary>
    public static readonly Vector4 PlainColor = new Vector4(0.85f, 0.85f, 0.85f, 0.55f);

    public readonly bool IsBall;

    /// <summary>Half the box's size; a ball's radius in X.</summary>
    public readonly Vector3 Half;

    public VolumeOutline(bool isBall, Vector3 half)
    {
        IsBall = isBall;
        Half = half;
    }

    /// <summary>The outline of a scene entry; false when it holds no volume and no trigger with a shape of its own.</summary>
    public static bool TryRead(JsonObject entry, out VolumeOutline outline)
    {
        outline = new VolumeOutline(false, Vector3.Zero);
        JsonObject? volume = entry["volume"] as JsonObject;
        if (volume is not null)
        {
            Vector3 size = ReadVector(volume["size"], new Vector3(4, 3, 4));
            bool ball = ReadText(volume["shape"]) == "ball";
            Vector3 half = size / 2;
            if (ball)
            {
                half = new Vector3(size.X / 2);
            }

            outline = new VolumeOutline(ball, half);
            return true;
        }

        JsonObject? trigger = entry["trigger"] as JsonObject;
        JsonObject? shape = null;
        if (trigger is not null)
        {
            shape = trigger["shape"] as JsonObject;
        }

        if (shape is null)
        {
            return false;
        }

        if (shape["box"] is JsonArray)
        {
            Vector3 half = ReadVector(shape["box"], Vector3.Zero);
            outline = new VolumeOutline(false, half);
            return half != Vector3.Zero;
        }

        JsonValue? sphere = shape["sphere"] as JsonValue;
        double radius;
        if (sphere is not null && sphere.TryGetValue(out radius) && radius > 0)
        {
            outline = new VolumeOutline(true, new Vector3((float)radius));
            return true;
        }

        return false;
    }

    /// <summary>Draws the outline through the entity's world matrix: solid when selected, else dashed.</summary>
    public void Draw(OverlayBuilder overlay, in Matrix4x4 world, Vector4 color, float widthPixels, bool selected)
    {
        if (IsBall)
        {
            Vector3 centre = world.Translation;
            float scale = new Vector3(world.M11, world.M12, world.M13).Length();
            float radius = Half.X * scale;
            Vector3 right = Vector3.TransformNormal(Vector3.UnitX, world);
            Vector3 up = Vector3.TransformNormal(Vector3.UnitY, world);
            Vector3 forward = Vector3.TransformNormal(Vector3.UnitZ, world);
            Vector3 xAxis = Vector3.Normalize(right);
            Vector3 yAxis = Vector3.Normalize(up);
            Vector3 zAxis = Vector3.Normalize(forward);
            overlay.AddCircle(centre, xAxis, radius, color, widthPixels, !selected);
            overlay.AddCircle(centre, yAxis, radius, color, widthPixels, !selected);
            overlay.AddCircle(centre, zAxis, radius, color, widthPixels, !selected);
            return;
        }

        Vector3 min = -Half;
        if (selected)
        {
            overlay.AddBox(min, Half, world, color, widthPixels);
        }
        else
        {
            overlay.AddDashedBox(min, Half, world, color, widthPixels);
        }
    }

    private static Vector3 ReadVector(JsonNode? node, Vector3 fallback)
    {
        JsonArray? array = node as JsonArray;
        if (array is null || array.Count < 3)
        {
            return fallback;
        }

        float x = ReadNumber(array[0]);
        float y = ReadNumber(array[1]);
        float z = ReadNumber(array[2]);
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

        return 0;
    }

    private static string ReadText(JsonNode? node)
    {
        JsonValue? value = node as JsonValue;
        string? text;
        if (value is not null && value.TryGetValue(out text) && text is not null)
        {
            return text;
        }

        return string.Empty;
    }
}
