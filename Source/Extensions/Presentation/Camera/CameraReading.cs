using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Presentation.Camera.Transitions;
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

    public static readonly string[] SwitchNames = new string[] { "switch", "push", "pop" };

    public static CameraSwitchType ReadSwitchType(FieldReader fields)
    {
        return (CameraSwitchType)fields.Word("switch"u8, SwitchNames, (int)CameraSwitchType.Switch);
    }
}
