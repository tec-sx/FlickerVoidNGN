using Straylight.Framework.Entities;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>What the director did, the camera it did it with and the number of the switch or fade that asked for it.</summary>
public readonly struct CameraEvent
{
    public readonly CameraEventType Type;
    public readonly Entity Camera;
    public readonly int Number;

    public CameraEvent(CameraEventType type, Entity camera, int number)
    {
        Type = type;
        Camera = camera;
        Number = number;
    }
}
