using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;

namespace Straylight.Editor.Core.Acts;

/// <summary>The keys over an act's stage among the editor's key bindings. Escape, which lets go of what is chosen, stays fixed.</summary>
public static class ActKeys
{
    public const string Section = "Acts";

    public const string Play = "Acts.Play";
    public const string Back = "Acts.Back";
    public const string On = "Acts.On";
    public const string Start = "Acts.Start";
    public const string End = "Acts.End";
    public const string Round = "Acts.Round";
    public const string Ghost = "Acts.Ghost";
    public const string Marks = "Acts.Marks";
    public const string Version = "Acts.Version";
    public const string Lacks = "Acts.Lacks";

    /// <summary>What a role's key begins with, before its number from 1.</summary>
    public const string Alone = "Acts.Alone";

    private static readonly ViewportKey[] Numbers = new ViewportKey[]
    {
        ViewportKey.One, ViewportKey.Two, ViewportKey.Three, ViewportKey.Four, ViewportKey.Five, ViewportKey.Six, ViewportKey.Seven, ViewportKey.Eight,
    };

    public static void Register(KeyBindings bindings)
    {
        bindings.Add(Section, "Play", "Play and pause", new KeyChord(ViewportKey.Space));
        bindings.Add(Section, "Back", "A frame back", new KeyChord(ViewportKey.Comma));
        bindings.Add(Section, "On", "A frame on", new KeyChord(ViewportKey.Period));
        bindings.Add(Section, "Start", "To the start", new KeyChord(ViewportKey.Home));
        bindings.Add(Section, "End", "To the end", new KeyChord(ViewportKey.End));
        bindings.Add(Section, "Round", "Go round, a lasting act its hold", new KeyChord(ViewportKey.L));
        bindings.Add(Section, "Ghost", "Ghost of another size", new KeyChord(ViewportKey.G));
        bindings.Add(Section, "Marks", "Show the marks", new KeyChord(ViewportKey.M));
        bindings.Add(Section, "Version", "Next version", new KeyChord(ViewportKey.V));
        bindings.Add(Section, "Lacks", "Why the versions can't play", new KeyChord(ViewportKey.V, ChordModifiers.Shift));
        for (int i = 0; i < Numbers.Length; i++)
        {
            string number = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            bindings.Add(Section, "Alone" + number, "Lanes of role " + number + " alone", new KeyChord(Numbers[i]));
        }
    }
}
