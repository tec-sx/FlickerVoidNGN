using System.Numerics;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// The Audio Manager's row for each of the Engine's 64 voice slots: whether a sound of its own holds it, and where that sound is
/// heard from, how loud it was asked to be, how much a wall dulls it and what was last sent, so only changes are sent. A voice
/// others start on the Sound Manager, as the music's, has no row here.
/// </summary>
internal sealed class SoundVoices
{
    public const byte Free = 0;
    public const byte Sound = 1;

    public readonly VoiceHandle[] Handles = new VoiceHandle[SoundManager.MaxVoices];
    public readonly byte[] Owners = new byte[SoundManager.MaxVoices];
    public readonly SoundDefinition?[] Sounds = new SoundDefinition?[SoundManager.MaxVoices];

    /// <summary>The entity a sound was played on, which a placed one follows and a loop ends with; none for a point.</summary>
    public readonly Entity[] Sources = new Entity[SoundManager.MaxVoices];
    public readonly Vector3[] Points = new Vector3[SoundManager.MaxVoices];

    /// <summary>Whether it is heard from a place: turned and faded with distance.</summary>
    public readonly bool[] Placed = new bool[SoundManager.MaxVoices];

    /// <summary>The play's own volume, its spread taken.</summary>
    public readonly float[] Gains = new float[SoundManager.MaxVoices];

    /// <summary>An emitter's volume over the play's; 1 for other sounds.</summary>
    public readonly float[] Scales = new float[SoundManager.MaxVoices];

    /// <summary>The emitter whose voice it is; none for other sounds.</summary>
    public readonly Entity[] Emitters = new Entity[SoundManager.MaxVoices];

    /// <summary>How much a wall dulls it now, eased toward <see cref="Blocked"/>, from 0 to 1.</summary>
    public readonly float[] Occlusion = new float[SoundManager.MaxVoices];
    public readonly bool[] Blocked = new bool[SoundManager.MaxVoices];

    public readonly float[] SentGains = new float[SoundManager.MaxVoices];
    public readonly Vector3[] SentDirections = new Vector3[SoundManager.MaxVoices];
    public readonly float[] SentCutoffs = new float[SoundManager.MaxVoices];

    public int Count;

    public void Take(VoiceHandle voice, byte owner)
    {
        int slot = voice.Slot;
        Handles[slot] = voice;
        Owners[slot] = owner;
        Sounds[slot] = null;
        Sources[slot] = Entity.None;
        Points[slot] = Vector3.Zero;
        Placed[slot] = false;
        Gains[slot] = 1;
        Scales[slot] = 1;
        Emitters[slot] = Entity.None;
        Occlusion[slot] = 0;
        Blocked[slot] = false;
        SentGains[slot] = -1;
        SentDirections[slot] = Vector3.Zero;
        SentCutoffs[slot] = AudioFormat.NoCutoff;
        Count++;
    }

    public void Release(int slot)
    {
        Handles[slot] = VoiceHandle.None;
        Owners[slot] = Free;
        Sounds[slot] = null;
        Count--;
    }

    /// <summary>The slot of a voice still in its row; -1 once it ended.</summary>
    public int Find(VoiceHandle voice)
    {
        if (voice.IsNone)
        {
            return -1;
        }

        int slot = voice.Slot;
        if (Handles[slot] != voice)
        {
            return -1;
        }

        return slot;
    }
}
