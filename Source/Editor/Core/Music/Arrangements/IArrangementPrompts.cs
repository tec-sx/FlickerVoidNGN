namespace FlickerVoid.Editor.Core.Music.Arrangements;

/// <summary>The questions an arrangement's edits ask the user before an edit that would lose work.</summary>
public interface IArrangementPrompts
{
    /// <summary>Asks what happens to a cue's clips when it is removed.</summary>
    Task<CueDeleteChoice> AskDeleteCue(string cue, int clips);
}
