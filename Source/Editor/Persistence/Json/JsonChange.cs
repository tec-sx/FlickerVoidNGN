using System.Buffers;
using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Editor.Persistence.Json;

/// <summary>
/// Puts what an edit changed on the values of a file. An object the file is read into writes all of it, every default or none, where a
/// file written by hand says what its writer found worth saying: only what differs between the object as read and as edited counts.
/// </summary>
internal static class JsonChange
{
    /// <summary>The file's values with the difference between the two texts of the object, as read and as edited.</summary>
    public static byte[] Apply(JsonElement file, JsonElement before, JsonElement after)
    {
        ArrayBufferWriter<byte> made = new ArrayBufferWriter<byte>();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(made))
        {
            Write(writer, file, before, after);
        }

        return made.WrittenSpan.ToArray();
    }

    private static void Write(Utf8JsonWriter writer, JsonElement file, JsonElement before, JsonElement after)
    {
        bool alike = file.ValueKind == after.ValueKind && before.ValueKind == after.ValueKind;
        if (JsonElement.DeepEquals(before, after))
        {
            file.WriteTo(writer);
        }
        else if (alike && after.ValueKind == JsonValueKind.Object)
        {
            WriteObject(writer, file, before, after);
        }
        else if (alike && after.ValueKind == JsonValueKind.Array && file.GetArrayLength() == before.GetArrayLength())
        {
            WriteList(writer, file, before, after);
        }
        else
        {
            after.WriteTo(writer);
        }
    }

    private static void WriteObject(Utf8JsonWriter writer, JsonElement file, JsonElement before, JsonElement after)
    {
        writer.WriteStartObject();
        JsonElement said;
        JsonElement was;
        foreach (JsonProperty member in after.EnumerateObject())
        {
            bool known = before.TryGetProperty(member.Name, out was);
            if (known && file.TryGetProperty(member.Name, out said))
            {
                writer.WritePropertyName(member.Name);
                Write(writer, said, was, member.Value);
            }
            else if (!known || !JsonElement.DeepEquals(was, member.Value))
            {
                member.WriteTo(writer);
            }
        }

        foreach (JsonProperty member in file.EnumerateObject())
        {
            if (!after.TryGetProperty(member.Name, out was) && !before.TryGetProperty(member.Name, out was))
            {
                member.WriteTo(writer);
            }
        }

        writer.WriteEndObject();
    }

    private static void WriteList(Utf8JsonWriter writer, JsonElement file, JsonElement before, JsonElement after)
    {
        List<JsonElement> said = new List<JsonElement>(file.EnumerateArray());
        List<JsonElement> were = new List<JsonElement>(before.EnumerateArray());
        List<JsonSlot> rows = JsonRows.Match(were, after);
        writer.WriteStartArray();
        for (int i = 0; i < rows.Count; i++)
        {
            int old = rows[i].Old;
            if (old >= 0)
            {
                Write(writer, said[old], were[old], rows[i].Value);
            }
            else
            {
                rows[i].Value.WriteTo(writer);
            }
        }

        writer.WriteEndArray();
    }
}
