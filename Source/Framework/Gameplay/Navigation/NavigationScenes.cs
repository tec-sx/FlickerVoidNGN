using System;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Navigation;

/// <summary>Reading the numbers and switches of the navigation kinds' scene entries, each with its default when left out.</summary>
internal static class NavigationScenes
{
    public static float ReadNumber(JsonElement row, ReadOnlySpan<byte> name, float fallback)
    {
        JsonElement value;
        if (row.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetSingle();
        }

        return fallback;
    }

    public static bool ReadSwitch(JsonElement row, ReadOnlySpan<byte> name, bool fallback)
    {
        JsonElement value;
        if (row.TryGetProperty(name, out value) && (value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False))
        {
            return value.GetBoolean();
        }

        return fallback;
    }

    public static float ToDegrees(float radians)
    {
        return radians * (180 / MathF.PI);
    }

    public static float ToRadians(float degrees)
    {
        return degrees * (MathF.PI / 180);
    }
}
