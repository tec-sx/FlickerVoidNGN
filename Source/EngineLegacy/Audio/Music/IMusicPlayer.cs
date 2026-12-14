using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>
/// What gameplay knows of music and ambience: it plays <c>music</c> data assets by their content path, one stack of arrangements
/// for each bus, and asks for their cues, layers and shots by tags, never touching the mixer, so another backend can stand behind it.
/// </summary>
public interface IMusicPlayer
{
    /// <summary>Plays an arrangement as its bus's lowest, taking the place of the one there on its next bar; playing the one that is there changes nothing.</summary>
    void Play(string music);

    /// <summary>Stops a bus's arrangements on the next bar of the one heard.</summary>
    void Stop(AudioBusType bus = AudioBusType.Music);

    /// <summary>
    /// Puts an arrangement over the one heard on its bus: on that one's next bar after the new one's fill-ins, which play over the
    /// bars before it, it is held where it is and the new one starts.
    /// </summary>
    void Push(string music);

    /// <summary>
    /// Takes the arrangement heard off the one below it: on its next bar its fill-outs play and the one below continues from where it
    /// was held, with the cue and layers wanted now.
    /// </summary>
    void Pop(AudioBusType bus = AudioBusType.Music);

    /// <summary>Asks for a tag, as a music area does while someone stands in it: it brings in the cues and layers that carry it, or a tag above it, and fires such shots; asked twice, it takes two releases.</summary>
    void Ask(Tag tag);

    void Release(Tag tag);

    /// <summary>Fires a shot of the arrangement heard by its name, on its next line of the grid.</summary>
    void PlayShot(string shot);

    /// <summary>The content path of the arrangement heard on a bus; null when there is none.</summary>
    string? GetCurrent(AudioBusType bus = AudioBusType.Music);

    /// <summary>The name of the cue heard on a bus; null in bars that play once or with nothing playing.</summary>
    string? GetCue(AudioBusType bus = AudioBusType.Music);

    /// <summary>The name of the cue a change on a bus is waiting to enter; null when none is.</summary>
    string? GetQueuedCue(AudioBusType bus = AudioBusType.Music);

    /// <summary>Where the arrangement heard on a bus is on its grid; bar 1, beat 1 without one or a tempo.</summary>
    MusicPosition GetPosition(AudioBusType bus = AudioBusType.Music);

    /// <summary>Whether a layer of the arrangement heard on a bus sounds or is coming in.</summary>
    bool IsLayerOn(string layer, AudioBusType bus = AudioBusType.Music);

    /// <summary>
    /// Jumps the arrangement heard on a bus to a bar (counted from 1, with fractions): its clips stop and start again there at once,
    /// without fills, and the cue there stays until another is asked for, so a place in the song can be heard without waiting for it.
    /// </summary>
    void Seek(double bar, AudioBusType bus = AudioBusType.Music);

    /// <summary>Stops a bus's arrangements now, fading over a few milliseconds, instead of on the next bar.</summary>
    void StopNow(AudioBusType bus = AudioBusType.Music);

    /// <summary>Silences the layers of this name without taking them out, as a mixer's mute does.</summary>
    void SetLayerMuted(string layer, bool muted);

    /// <summary>Hears only the layers soloed, while any is.</summary>
    void SetLayerSoloed(string layer, bool soloed);

    /// <summary>Scales the layers of this name, from 0 up, on top of their arrangement's own gain.</summary>
    void SetLayerGain(string layer, float gain);

    /// <summary>The loudest sample, 0 to 1, a layer of the arrangement heard on a bus put out since this was last asked.</summary>
    float TakeLayerLevel(string layer, AudioBusType bus = AudioBusType.Music);
}
