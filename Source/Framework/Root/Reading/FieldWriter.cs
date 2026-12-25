using System;
using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Reading;

/// <summary>Writes the vectors, rotations and lists of numbers that <see cref="FieldReader"/> reads, as arrays of their parts.</summary>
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

    /// <summary>The numbers in lists of so many each, as <see cref="FieldReader.Lists"/> reads them.</summary>
    public static void Lists(Utf8JsonWriter writer, ReadOnlySpan<byte> name, ReadOnlySpan<float> values, int numbers)
    {
        writer.WriteStartArray(name);
        for (int i = 0; i < values.Length; i++)
        {
            if (i % numbers == 0)
            {
                writer.WriteStartArray();
            }

            writer.WriteNumberValue(values[i]);
            if (i % numbers == numbers - 1)
            {
                writer.WriteEndArray();
            }
        }

        writer.WriteEndArray();
    }

    /// <summary>The number, unless it is the one a row without it is read with.</summary>
    public static void Unless(Utf8JsonWriter writer, string name, float value, float usual)
    {
        if (value != usual)
        {
            writer.WriteNumber(name, value);
        }
    }
}
