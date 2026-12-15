using System;

namespace Straylight.Framework.Presentation.Audio.Music;

/// <summary>A voice the sequencer ends: from a mixer frame, fading over a number of frames; one that starts no sooner never sounds.</summary>
public readonly struct MusicVoiceStop : IEquatable<MusicVoiceStop>
{
    public readonly int Id;
    public readonly long Frame;
    public readonly long Fade;

    public MusicVoiceStop(int id, long frame, long fade)
    {
        Id = id;
        Frame = frame;
        Fade = fade;
    }

    public bool Equals(MusicVoiceStop other)
    {
        return Id == other.Id && Frame == other.Frame && Fade == other.Fade;
    }

    public override bool Equals(object? obj)
    {
        if (obj is MusicVoiceStop other)
        {
            return Equals(other);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Id, Frame, Fade);
    }
}
