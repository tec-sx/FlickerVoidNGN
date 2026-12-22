namespace Straylight.Extensions.Camera;

/// <summary>What the director did: a camera went live, or a transition ended.</summary>
public enum CameraEventType : byte
{
    Live,
    TransitionEnded,
}
