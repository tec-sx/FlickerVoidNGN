using System;
using System.Text.Json;

namespace Straylight.Extensions.Presentation.Environment;

/// <summary>Reading the environment's scene rows: numbers and texts, each with what stands when it is left out.</summary>
internal static class EnvironmentReading
{
    public static float ReadNumber(JsonElement data, ReadOnlySpan<byte> name, float fallback, float least, float most)
    {
        JsonElement value;
        if (!data.TryGetProperty(name, out value) || value.ValueKind != JsonValueKind.Number)
        {
            return fallback;
        }

        return Math.Clamp(value.GetSingle(), least, most);
    }

    public static string ReadText(JsonElement data, ReadOnlySpan<byte> name, string fallback)
    {
        JsonElement value;
        if (!data.TryGetProperty(name, out value) || value.ValueKind != JsonValueKind.String)
        {
            return fallback;
        }

        string? text = value.GetString();
        if (text is null)
        {
            return fallback;
        }

        return text;
    }
}
