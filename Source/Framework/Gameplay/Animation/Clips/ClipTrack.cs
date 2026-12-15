namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>An animated track of a compressed clip: the clip joint it moves and which part of it.</summary>
public readonly struct ClipTrack
{
    public readonly int Joint;

    public readonly TrackPart Part;

    public ClipTrack(int joint, TrackPart part)
    {
        Joint = joint;
        Part = part;
    }
}
