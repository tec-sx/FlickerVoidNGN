namespace Straylight.Extensions.Presentation.Camera.Cues;

/// <summary>When an area's cue switches: as someone enters, as the last one leaves, or both, going back on the way out.</summary>
public enum CameraCueOnType : byte
{
    Enter,
    Exit,
    Both,
}
