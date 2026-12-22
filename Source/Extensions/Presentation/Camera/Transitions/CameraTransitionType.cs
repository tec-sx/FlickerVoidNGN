namespace Straylight.Extensions.Presentation.Camera.Transitions;

/// <summary>How one camera gives way to the next: at once, the picture moving there, through a colour, or one picture melting into the other.</summary>
public enum CameraTransitionType : byte
{
    Cut,
    Blend,
    Fade,
    Dissolve,
}
