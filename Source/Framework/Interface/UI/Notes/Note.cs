using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;

namespace Straylight.Framework.UI.Notes;

/// <summary>A note of what just happened, on show for its time.</summary>
public sealed partial class Note : ViewModel
{
    public readonly LocalizedText Text;

    /// <summary>What happened to what the note is about (TAKEN, UPDATED), shown after it; empty for none.</summary>
    public readonly LocalizedText Word;

    /// <summary>Its icon by the name the views know it by; null for none.</summary>
    public readonly string? Icon;

    internal float SecondsLeft;

    internal Note(in LocalizedText text, in LocalizedText word, string? icon, float seconds)
    {
        Text = text;
        Word = word;
        Icon = icon;
        SecondsLeft = seconds;
    }
}
