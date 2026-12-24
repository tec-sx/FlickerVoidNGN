namespace Straylight.Tools.Language;

/// <summary>Something wrong in a text, with its place.</summary>
internal readonly struct TextProblem
{
    public TextProblem(int start, int end, string message)
    {
        Start = start;
        End = end;
        Message = message;
    }

    public readonly int Start;
    public readonly int End;
    public readonly string Message;
}
