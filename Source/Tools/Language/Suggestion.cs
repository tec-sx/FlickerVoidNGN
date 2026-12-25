namespace Straylight.Tools.Language;

/// <summary>Something that can be written at a place, over what stands there now.</summary>
internal readonly struct Suggestion
{
    public Suggestion(int start, int end, string text, string help, bool isField)
    {
        Start = start;
        End = end;
        Text = text;
        Help = help;
        IsField = isField;
    }

    public readonly int Start;
    public readonly int End;

    /// <summary>The JSON to write.</summary>
    public readonly string Text;
    public readonly string Help;
    public readonly bool IsField;
}
