namespace Straylight.Tools.Language;

/// <summary>
/// The schemas a game wrote into its <c>.schemas</c> folder, read again when it writes them again. A file's extension names its schema:
/// <c>.sldata</c> goes by <c>data.schema.json</c>.
/// </summary>
internal sealed class SchemaFolder
{
    private const string FolderName = ".schemas";
    private const string FileExtension = ".sl";

    private readonly string _folder;
    private readonly Dictionary<string, SchemaFile> _files = new Dictionary<string, SchemaFile>(StringComparer.Ordinal);

    public SchemaFolder(string folder)
    {
        _folder = folder;
    }

    /// <summary>The schemas of the project the file is in, the nearest folder above it that has some; null when none has.</summary>
    public static string? FindAbove(string path)
    {
        string? folder = Path.GetDirectoryName(path);
        while (folder is not null)
        {
            string schemas = Path.Combine(folder, FolderName);
            if (Directory.Exists(schemas))
            {
                return schemas;
            }

            folder = Path.GetDirectoryName(folder);
        }

        return null;
    }

    /// <summary>The schema for a file of this path; null when the game wrote none for its extension.</summary>
    public Schema? FindFor(string path)
    {
        string extension = Path.GetExtension(path);
        if (!extension.StartsWith(FileExtension, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string kind = extension.Substring(FileExtension.Length).ToLowerInvariant();
        return Open(kind + ".schema.json")?.Root;
    }

    public SchemaFile? Open(string name)
    {
        string path = Path.Combine(_folder, name);
        if (!File.Exists(path))
        {
            return null;
        }

        SchemaFile? file;
        if (!_files.TryGetValue(name, out file) || file.Written != File.GetLastWriteTimeUtc(path))
        {
            file = new SchemaFile(this, path);
            _files[name] = file;
        }

        return file;
    }
}
