using System.Text.Json;

namespace Straylight.Tools.Language;

/// <summary>A schema file as it was when read, with the folder that holds those it names.</summary>
internal sealed class SchemaFile
{
    private readonly SchemaFolder _folder;
    private readonly JsonDocument _document;

    public SchemaFile(SchemaFolder folder, string path)
    {
        _folder = folder;
        Written = File.GetLastWriteTimeUtc(path);
        byte[] text = File.ReadAllBytes(path);
        _document = JsonDocument.Parse(text);
    }

    public DateTime Written { get; }

    public Schema Root
    {
        get
        {
            return new Schema(this, _document.RootElement);
        }
    }

    /// <summary>What a <c>$ref</c> names, <c>#/definitions/tag</c> in this file or <c>item.schema.json</c> beside it; null for nothing.</summary>
    public Schema? Find(string reference)
    {
        int hash = reference.IndexOf('#');
        if (hash < 0)
        {
            return _folder.Open(reference)?.Root;
        }

        JsonElement found = _document.RootElement;
        string[] steps = reference.Substring(hash + 1).Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < steps.Length; i++)
        {
            string name = steps[i].Replace("~1", "/").Replace("~0", "~");
            int index;
            if (found.ValueKind == JsonValueKind.Array && int.TryParse(name, out index) && index < found.GetArrayLength())
            {
                found = found[index];
            }
            else if (found.ValueKind != JsonValueKind.Object || !found.TryGetProperty(name, out found))
            {
                return null;
            }
        }

        return new Schema(this, found);
    }
}
