namespace Straylight.Tools.Language;

/// <summary>A value of a JSON text with its place in it and the schemas found to describe it.</summary>
internal sealed class JsonPiece
{
    public JsonPiece(JsonPieceType type, int start)
    {
        Type = type;
        Start = start;
        End = start;
    }

    public JsonPieceType Type { get; set; }

    public int Start { get; }

    /// <summary>The place after its last character.</summary>
    public int End { get; set; }

    /// <summary>Whether an object or an array has its closing sign; one that has none goes on to the end of the text.</summary>
    public bool IsClosed { get; set; }

    /// <summary>A text's words, or a number as written.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>An object's fields, in the order written.</summary>
    public List<JsonField> Fields { get; } = new List<JsonField>();

    /// <summary>An array's values.</summary>
    public List<JsonPiece> Items { get; } = new List<JsonPiece>();

    /// <summary>The schemas that describe it here, once the text was checked.</summary>
    public List<Schema> Schemas { get; } = new List<Schema>();

    public JsonField? Find(string name)
    {
        for (int i = 0; i < Fields.Count; i++)
        {
            if (Fields[i].Name == name)
            {
                return Fields[i];
            }
        }

        return null;
    }
}
