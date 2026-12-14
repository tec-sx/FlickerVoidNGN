namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>What to do with the clips of a cue being removed: keep them as bars that play once, remove them too, or keep the cue.</summary>
public enum CueDeleteChoice
{
    Cancel,
    KeepClips,
    RemoveClips,
}
