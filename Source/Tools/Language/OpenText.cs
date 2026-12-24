namespace Straylight.Tools.Language;

/// <summary>A file as the IDE shows it now, checked by its project's schema where it has one.</summary>
internal sealed class OpenText
{
    private OpenText(string text)
    {
        Text = text;
        Lines = new TextLines(text);
        JsonText read = new JsonText(text);
        Root = read.Root;
        Problems = read.Problems;
    }

    public string Text { get; }

    public TextLines Lines { get; }

    public JsonPiece Root { get; }

    public List<TextProblem> Problems { get; }

    public static OpenText Read(string text, Schema? schema)
    {
        OpenText read = new OpenText(text);
        if (schema is not null)
        {
            SchemaCheck.Check(read.Root, schema.Value, read.Problems);
        }

        return read;
    }
}
