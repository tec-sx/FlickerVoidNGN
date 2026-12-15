namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// A window of a clip from and to a time in seconds in which a joint, or the character's root where it names none, is bent to
/// reach the game's target of a name, such as the right hand to a door's handle; what it warps.
/// </summary>
public readonly struct ClipWarp
{
    public readonly string Joint;

    public readonly string Target;

    public readonly float From;

    public readonly float To;

    public readonly WarpChannels Channels;

    public ClipWarp(string joint, string target, float from, float to, WarpChannels channels)
    {
        Joint = joint;
        Target = target;
        From = from;
        To = to;
        Channels = channels;
    }
}
