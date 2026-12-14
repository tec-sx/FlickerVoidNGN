using System.Diagnostics;

namespace FlickerVoid.EngineLegacy.Animation.Frames;

/// <summary>
/// What the animation system's frames cost and hold: each phase's time, averaged over about the last second as the game's frame
/// times are, and the characters the last frame gathered: how many it worked out anew, how many held their pose, and how many
/// an animator plays through a setup.
/// </summary>
public sealed class AnimationStatistics
{
    private const double Blend = 0.05;

    private bool _started;

    /// <summary>Milliseconds a frame gathering the characters, on the calling thread.</summary>
    public double Gathering { get; private set; }

    /// <summary>Milliseconds a frame updating and evaluating them, on the workers.</summary>
    public double Updating { get; private set; }

    /// <summary>Milliseconds a frame turning their poses into skins, on the workers.</summary>
    public double Skinning { get; private set; }

    /// <summary>Milliseconds a frame moving them by their root motion, sending their events and placing what hangs on sockets.</summary>
    public double Finishing { get; private set; }

    /// <summary>Milliseconds a frame in all four phases.</summary>
    public double Total => Gathering + Updating + Skinning + Finishing;

    /// <summary>The characters the last frame gathered.</summary>
    public int Characters { get; private set; }

    /// <summary>Of them, those whose pose was worked out anew.</summary>
    public int Changed { get; private set; }

    /// <summary>Of them, those that held their pose, which was copied rather than worked out again.</summary>
    public int Held => Characters - Changed;

    /// <summary>Of them, those an animator plays through a setup; the rest play their mesh's own takes.</summary>
    public int Animators { get; private set; }

    /// <summary>Takes a frame's phases, in stopwatch ticks, into the averages.</summary>
    internal void Record(long gathering, long updating, long skinning, long finishing)
    {
        Gathering = Average(Gathering, gathering);
        Updating = Average(Updating, updating);
        Skinning = Average(Skinning, skinning);
        Finishing = Average(Finishing, finishing);
        _started = true;
    }

    /// <summary>Counts the characters a frame gathered.</summary>
    internal void Count(List<Character> characters)
    {
        int changed = 0;
        int animators = 0;
        foreach (Character character in characters)
        {
            if (character.Changed)
            {
                changed++;
            }

            if (character is GraphCharacter)
            {
                animators++;
            }
        }

        Characters = characters.Count;
        Changed = changed;
        Animators = animators;
    }

    private double Average(double average, long ticks)
    {
        double milliseconds = ticks * 1000.0 / Stopwatch.Frequency;
        if (!_started)
        {
            return milliseconds;
        }

        return average + ((milliseconds - average) * Blend);
    }
}
