namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>An objective in the journal: its text, done or not, and whether it may be left.</summary>
public sealed class JournalObjective
{
    public JournalObjective(string text, bool isDone, bool isOptional)
    {
        Text = text;
        IsDone = isDone;
        IsOptional = isOptional;
    }

    public string Text { get; }

    public bool IsDone { get; }

    public bool IsOptional { get; }
}
