using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>An objective in the journal: its text, done or not, and whether it may be left.</summary>
public sealed partial class JournalObjective : ViewModel
{
    public readonly LocalizedText Text;
    public readonly bool IsDone;
    public readonly bool IsOptional;

    public JournalObjective(LocalizedText text, bool isDone, bool isOptional)
    {
        Text = text;
        IsDone = isDone;
        IsOptional = isOptional;
    }
}
