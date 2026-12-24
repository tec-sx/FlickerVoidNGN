namespace Straylight.Tools.Language;

/// <summary>A field of an object in a JSON text: its name, the place of the name with its quotes, and its value.</summary>
internal sealed class JsonField
{
    public JsonField(string name, int start, int end, int colon, JsonPiece value)
    {
        Name = name;
        Start = start;
        End = end;
        Colon = colon;
        Value = value;
    }

    public string Name { get; }

    public int Start { get; }

    public int End { get; }

    /// <summary>The place of the colon after the name; -1 while there is none.</summary>
    public int Colon { get; }

    public JsonPiece Value { get; }
}
