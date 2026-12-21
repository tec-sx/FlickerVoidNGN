using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation;

/// <summary>Writing the vectors and rotations of the animation kinds' scene entries.</summary>
internal static class AnimationScenes
{
    public static void WriteVector(Utf8JsonWriter writer, string name, Vector3 value)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteEndArray();
    }

    public static void WriteRotation(Utf8JsonWriter writer, string name, Quaternion value)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteNumberValue(value.W);
        writer.WriteEndArray();
    }
}
