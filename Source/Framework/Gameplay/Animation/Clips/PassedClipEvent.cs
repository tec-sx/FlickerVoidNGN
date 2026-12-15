namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>A clip's event passed while an actor played it: its name, the clip's, and how far into the update it was reached.</summary>
public readonly struct PassedClipEvent
{
    public readonly string Name;

    public readonly string Clip;

    public readonly float Delay;

    public PassedClipEvent(string name, string clip, float delay)
    {
        Name = name;
        Clip = clip;
        Delay = delay;
    }
}
