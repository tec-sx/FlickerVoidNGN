using System.Buffers;
using System.Text.Json;

namespace Straylight.Framework.Scenes;

/// <summary>A scene file's frame as people read it in a diff: one entity to a line.</summary>
internal static class SceneWriting
{
    public static void WriteStart(ArrayBufferWriter<byte> output, string? schema)
    {
        Append(output, "{\n");
        if (schema is not null)
        {
            Append(output, "  \"$schema\": ");
            Utf8JsonWriter writer = new Utf8JsonWriter(output);
            writer.WriteStringValue(schema);
            writer.Dispose();
            Append(output, ",\n");
        }

        Append(output, "  \"entities\": [");
    }

    public static void WriteSeparator(ArrayBufferWriter<byte> output, bool first)
    {
        if (first)
        {
            Append(output, "\n    ");
        }
        else
        {
            Append(output, ",\n    ");
        }
    }

    public static void WriteEnd(ArrayBufferWriter<byte> output)
    {
        Append(output, "\n  ]\n}\n");
    }

    private static void Append(ArrayBufferWriter<byte> output, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            output.GetSpan(1)[0] = (byte)text[i];
            output.Advance(1);
        }
    }
}
