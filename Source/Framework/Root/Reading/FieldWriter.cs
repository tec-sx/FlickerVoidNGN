using System;
using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Reading;

/// <summary>Writes the vectors and rotations that <see cref="FieldReader"/> reads, as arrays of their parts.</summary>
public static class FieldWriter
{
    public static void Vector(Utf8JsonWriter writer, ReadOnlySpan<byte> name, Vector3 value)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteEndArray();
    }

    public static void Rotation(Utf8JsonWriter writer, ReadOnlySpan<byte> name, Quaternion value)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteNumberValue(value.W);
        writer.WriteEndArray();
    }
}
