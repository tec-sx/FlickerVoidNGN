namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>The questions an arrangement's edits ask the user before an edit that would lose work.</summary>
public interface IArrangementPrompts
{
    /// <summary>Asks what happens to a cue's clips when it is removed.</summary>
    Task<CueDeleteChoice> AskDeleteCue(string cue, int clips);

    /// <summary>Asks a question that an edit reaching past what was picked needs answered first; true for yes.</summary>
    Task<bool> Confirm(string question, string detail, string yes, string no = "Cancel");

    /// <summary>Asks for a name, such as a new group's, starting from one given; null when cancelled.</summary>
    Task<string?> AskName(string question, string name);
}
