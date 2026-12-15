namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>A named moment in a clip, such as a foot touching the ground, sent when playback passes it.</summary>
public readonly struct ClipEvent
{
    public readonly string Name;

    public readonly float Time;

    public ClipEvent(string name, float time)
    {
        Name = name;
        Time = time;
    }
}
