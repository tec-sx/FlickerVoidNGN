namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>A scope a timeline plays into in place of the character's machine or animator: the timeline's play, null until a restored one claims it, and what it plays.</summary>
internal readonly struct HeldScope
{
    public readonly object? Owner;

    public readonly string Path;

    public HeldScope(object? owner, string path)
    {
        Owner = owner;
        Path = path;
    }
}
