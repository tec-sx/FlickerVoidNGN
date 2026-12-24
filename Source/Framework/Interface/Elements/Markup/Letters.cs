namespace Straylight.Framework.Elements.Markup;

/// <summary>Whether a text begins or ends with a letter, for code the build's own tools share, whose .NET asks only by texts.</summary>
internal static class Letters
{
    public static bool BeginsWith(string text, char letter)
    {
        return text.Length > 0 && text[0] == letter;
    }

    public static bool EndsWith(string text, char letter)
    {
        return text.Length > 0 && text[text.Length - 1] == letter;
    }
}
