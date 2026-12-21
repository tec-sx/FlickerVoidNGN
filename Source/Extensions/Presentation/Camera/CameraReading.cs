using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>What the camera's files share beyond <see cref="FieldReader"/>: switch types by name and colours written.</summary>
internal static class CameraReading
{
    public static void WriteVector(Utf8JsonWriter writer, string name, Vector3 vector)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(vector.X);
        writer.WriteNumberValue(vector.Y);
        writer.WriteNumberValue(vector.Z);
        writer.WriteEndArray();
    }

    public static CameraSwitchType ReadSwitchType(FieldReader fields, out string? problem)
    {
        problem = null;
        string text = fields.Text("switch"u8, "switch");
        switch (text)
        {
            case "switch":
                return CameraSwitchType.Switch;
            case "push":
                return CameraSwitchType.Push;
            case "pop":
                return CameraSwitchType.Pop;
            default:
                problem = "its switch \"" + text + "\" is none of switch, push and pop.";
                return CameraSwitchType.Switch;
        }
    }

    public static string GetName(CameraSwitchType type)
    {
        switch (type)
        {
            case CameraSwitchType.Push:
                return "push";
            case CameraSwitchType.Pop:
                return "pop";
            default:
                return "switch";
        }
    }
}
