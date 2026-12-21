using System;

namespace Straylight.Engine.Managers.Sound;

/// <summary>
/// Names a voice in four bytes: its slot (one of the 64) in the low 6 bits and the slot's generation above, so a handle stops
/// matching once its voice has ended and the slot plays another. The zero value is <see cref="None"/>.
/// </summary>
public readonly struct VoiceHandle : IEquatable<VoiceHandle>
{
    public const int SlotBits = 6;

    public static readonly VoiceHandle None;

    public readonly int Id;

    internal VoiceHandle(int slot, int generation)
    {
        Id = (generation << SlotBits) | slot;
    }

    public bool IsNone
    {
        get
        {
            return Id == 0;
        }
    }

    /// <summary>The voice's slot, from 0 to 63: its place in <see cref="SoundMeters.VoicePeaks"/>.</summary>
    public int Slot
    {
        get
        {
            return Id & (SoundManager.MaxVoices - 1);
        }
    }

    internal int Generation
    {
        get
        {
            return Id >> SlotBits;
        }
    }

    public static bool operator ==(VoiceHandle left, VoiceHandle right)
    {
        return left.Id == right.Id;
    }

    public static bool operator !=(VoiceHandle left, VoiceHandle right)
    {
        return left.Id != right.Id;
    }

    public bool Equals(VoiceHandle other)
    {
        return Id == other.Id;
    }

    public override bool Equals(object? obj)
    {
        if (obj is VoiceHandle)
        {
            VoiceHandle other = (VoiceHandle)obj;
            return Id == other.Id;
        }

        return false;
    }

    public override int GetHashCode()
    {
        return Id;
    }
}
