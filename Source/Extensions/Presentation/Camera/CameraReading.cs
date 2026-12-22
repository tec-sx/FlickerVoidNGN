using Straylight.Extensions.Presentation.Camera.Transitions;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>The names of the switch types, which the camera's cues and its effects share.</summary>
internal static class CameraReading
{
    public static readonly string[] SwitchNames = new string[] { "switch", "push", "pop" };

    public static CameraSwitchType ReadSwitchType(FieldReader fields)
    {
        return (CameraSwitchType)fields.Word("switch"u8, SwitchNames, (int)CameraSwitchType.Switch);
    }
}
