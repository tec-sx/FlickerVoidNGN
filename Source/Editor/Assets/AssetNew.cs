namespace Straylight.Editor.Assets;

/// <summary>
/// What New writes of an asset type: the menu entry, the new file's name before its number and extension, and its text.
/// </summary>
public sealed record AssetNew(string Label, string FileName, Func<string> Write)
{
    /// <summary>The New menu's group the entry sits in; null for none.</summary>
    public string? Group { get; init; }

    /// <summary>Writes a JSON object with the members <paramref name="body"/> holds, if any.</summary>
    public static Func<string> Json(string? body)
    {
        string text = "{\n}\n";
        if (body is not null)
        {
            text = "{\n  " + body + "\n}\n";
        }

        return () => text;
    }
}
