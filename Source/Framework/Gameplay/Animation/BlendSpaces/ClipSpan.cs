namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>Where a blend space's clip plays over a step, in its seconds: from and to when, how far in all, and how often it passes its end.</summary>
internal readonly struct ClipSpan
{
    public readonly float From;

    public readonly float To;

    public readonly float Played;

    public readonly int Wraps;

    public ClipSpan(float from, float to, float played, int wraps)
    {
        From = from;
        To = to;
        Played = played;
        Wraps = wraps;
    }
}
