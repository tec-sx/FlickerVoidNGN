namespace Straylight.Engine.Managers.Sound.Voices;

/// <summary>
/// The 64 voices as the main thread sees them: which slots are taken, each slot's generation, and the clip it plays. A slot is taken
/// when a voice is started and given back at the Update that takes its end, so the sound thread never meets two voices in one slot.
/// </summary>
internal sealed class VoiceSlots
{
    private const int MaxGeneration = int.MaxValue >> VoiceHandle.SlotBits;

    private readonly int[] _generation = new int[SoundManager.MaxVoices];
    private readonly bool[] _taken = new bool[SoundManager.MaxVoices];
    private readonly SoundClip?[] _clips = new SoundClip?[SoundManager.MaxVoices];
    private readonly int[] _free = new int[SoundManager.MaxVoices];
    private int _freeCount;

    public VoiceSlots()
    {
        for (int slot = 0; slot < SoundManager.MaxVoices; slot++)
        {
            _generation[slot] = 1;
            _free[slot] = SoundManager.MaxVoices - 1 - slot;
        }

        _freeCount = SoundManager.MaxVoices;
    }

    /// <summary>The slots taken.</summary>
    public int Taken
    {
        get
        {
            return SoundManager.MaxVoices - _freeCount;
        }
    }

    /// <summary>A free slot's handle, or <see cref="VoiceHandle.None"/> when all 64 are taken.</summary>
    public VoiceHandle Take()
    {
        if (_freeCount == 0)
        {
            return VoiceHandle.None;
        }

        _freeCount--;
        int slot = _free[_freeCount];
        _taken[slot] = true;
        return new VoiceHandle(slot, _generation[slot]);
    }

    public void SetClip(int slot, SoundClip clip)
    {
        _clips[slot] = clip;
    }

    /// <summary>Whether the handle names the voice its slot holds now.</summary>
    public bool IsCurrent(VoiceHandle voice)
    {
        if (voice.IsNone)
        {
            return false;
        }

        int slot = voice.Slot;
        return _taken[slot] && _generation[slot] == voice.Generation;
    }

    /// <summary>The handle of the voice a taken slot holds.</summary>
    public VoiceHandle HandleOf(int slot)
    {
        return new VoiceHandle(slot, _generation[slot]);
    }

    /// <summary>Gives a slot back and returns the clip its voice played, if any; the slot's next voice has the next generation.</summary>
    public SoundClip? Release(int slot)
    {
        SoundClip? clip = _clips[slot];
        _clips[slot] = null;
        _taken[slot] = false;
        int generation = _generation[slot] + 1;
        if (generation > MaxGeneration)
        {
            generation = 1;
        }

        _generation[slot] = generation;
        _free[_freeCount] = slot;
        _freeCount++;
        return clip;
    }
}
