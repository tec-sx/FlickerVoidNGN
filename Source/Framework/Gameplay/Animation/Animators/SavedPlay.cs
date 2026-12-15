namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// What a scope played when the game was saved: the clip, take or blend space, the time and phase of its play, and whether a
/// timeline held the scope.
/// </summary>
public sealed class SavedPlay
{
    public readonly string Plays;

    public readonly float Time;

    public readonly float Phase;

    public readonly bool Held;

    public SavedPlay(string plays, float time, float phase, bool held)
    {
        Plays = plays;
        Time = time;
        Phase = phase;
        Held = held;
    }
}
