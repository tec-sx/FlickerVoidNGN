namespace Straylight.Tools.Builder.Formats;

/// <summary>
/// Names the builder and the source folders a development build's content came from, so the running game can keep them built.
/// The game's build writes it into the content folder as <see cref="FileName"/>, one <c>key=value</c> per line
/// (<c>dotnet</c>, <c>builder</c>, and <c>folder=source|output folder under the content root</c>, or <c>engine=</c> for the engine's own); published games leave it out.
/// </summary>
public sealed class ContentBuildManifest
{
    public const string FileName = ".content-build";

    /// <summary>The file beside the manifest that the watching builder keeps open while it runs, so only one builder watches; the content watcher leaves it alone.</summary>
    public const string LockFileName = FileName + ".lock";

    private static readonly string ParentPrefix = ".." + Path.DirectorySeparatorChar;

    private ContentBuildManifest(string dotnet, string builder, IReadOnlyList<ContentBuildFolder> folders)
    {
        Dotnet = dotnet;
        Builder = builder;
        Folders = folders;
    }

    public string Dotnet { get; }

    public string Builder { get; }

    public IReadOnlyList<ContentBuildFolder> Folders { get; }

    /// <summary>Reads the manifest in a content folder, or returns null when it has none.</summary>
    public static ContentBuildManifest? Find(string contentRoot)
    {
        string path = Path.Combine(contentRoot, FileName);
        if (!File.Exists(path))
        {
            return null;
        }

        return Read(path);
    }

    /// <summary>
    /// What a file or folder of the built content is built from; null for the engine's, and for one no folder holds. The deepest folder
    /// that holds it counts, as the game's own content is built around the others.
    /// </summary>
    public string? FindSource(string path)
    {
        ContentBuildFolder? found = null;
        string inside = string.Empty;
        foreach (ContentBuildFolder folder in Folders)
        {
            string relative = Path.GetRelativePath(folder.Output, path);
            bool outside = Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(ParentPrefix, StringComparison.Ordinal);
            if (!outside && (found is null || folder.Output.Length > found.Output.Length))
            {
                found = folder;
                inside = relative;
            }
        }

        if (found is null || found.Engine)
        {
            return null;
        }

        if (inside == ".")
        {
            return found.Source;
        }

        return Path.Combine(found.Source, inside);
    }

    public static ContentBuildManifest Read(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string root = Path.GetDirectoryName(fullPath)!;
        string dotnet = "dotnet";
        string builder = string.Empty;
        List<ContentBuildFolder> folders = [];
        foreach (string line in File.ReadLines(path))
        {
            int separator = line.IndexOf('=', StringComparison.Ordinal);
            if (separator < 0)
            {
                continue;
            }

            string key = line[..separator];
            string value = line[(separator + 1)..];
            switch (key)
            {
                case "dotnet":
                    dotnet = value;
                    break;
                case "builder":
                    builder = value;
                    break;
                case "folder":
                case "engine":
                    string[] parts = value.Split('|');
                    string output = Path.GetFullPath(parts[1], root);
                    string trimmed = Path.TrimEndingDirectorySeparator(output);
                    bool engine = key == "engine";
                    folders.Add(new ContentBuildFolder(parts[0], trimmed, engine));
                    break;
            }
        }

        return new ContentBuildManifest(dotnet, builder, folders);
    }
}
