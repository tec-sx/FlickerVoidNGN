namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>What a save keeps of the music: each bus's arrangements from the lowest up with their bars, and the tags scripts asked for.</summary>
public sealed class MusicSaveState
{
    public List<SavedArrangement> Arrangements { get; set; } = [];

    public List<string> Asks { get; set; } = [];
}
