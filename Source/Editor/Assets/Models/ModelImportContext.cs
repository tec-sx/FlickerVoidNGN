using System.Text.Json;

using FlickerVoid.Tools.Builder.Formats;

using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Editor.Assets.Models;

/// <summary>
/// What the models of one import share, read once as it opens: the content, its catalogs, the skeleton files of the built
/// content (the engine's among them) and the game's clip files by the take they play.
/// </summary>
internal sealed class ModelImportContext
{
    public ModelImportContext(IContentManager content, ImportSources imports)
    {
        Content = content;
        Imports = imports;
        Catalogs = AssetCatalog.ForContent(content);
        Skeletons = FindSkeletons(content);
        Clips = FindClips(content);
    }

    public IContentManager Content { get; }

    public ImportSources Imports { get; }

    public IReadOnlyList<AssetCatalog> Catalogs { get; }

    /// <summary>The skeleton files by content path, each with its joints' names.</summary>
    public IReadOnlyList<(string Path, IReadOnlyList<string> Joints)> Skeletons { get; }

    /// <summary>The clip files by the source they name (<c>Fox.glb#Walk</c>).</summary>
    public IReadOnlyDictionary<string, string> Clips { get; }

    /// <summary>The content's folders by path, but for code folders, which a clips folder may be chosen from.</summary>
    public IReadOnlyList<string> Folders { get; init; } = [];

    /// <summary>The schema a new file at the content path names, relative to its folder.</summary>
    public string GetSchemaPath(string path, string schema)
    {
        int slash = path.LastIndexOf('/');
        string folder = slash < 0 ? "" : path[..slash];
        AssetCatalog catalog = AssetCatalog.FindHolding(Catalogs, folder);
        return catalog.GetSchemaPath(folder, schema);
    }

    private static List<(string Path, IReadOnlyList<string> Joints)> FindSkeletons(IContentManager content)
    {
        List<(string Path, IReadOnlyList<string> Joints)> found = [];
        IEnumerable<string> files = Directory.EnumerateFiles(content.RootDirectory, "*" + SkeletonFile.Extension, SearchOption.AllDirectories);
        foreach (string fullPath in files)
        {
            string relative = Path.GetRelativePath(content.RootDirectory, fullPath);
            string path = relative.Replace(Path.DirectorySeparatorChar, '/');
            if (path.StartsWith('.') || path.Contains("/.", StringComparison.Ordinal))
            {
                continue;
            }

            SkeletonFile? file = ReadSkeleton(fullPath, path);
            if (file is not null)
            {
                List<string> names = [.. file.Joints.Select(static joint => joint.Name)];
                found.Add((path, names));
            }
        }

        found.Sort(static (first, second) => StringComparer.OrdinalIgnoreCase.Compare(first.Path, second.Path));
        return found;
    }

    private static Dictionary<string, string> FindClips(IContentManager content)
    {
        Dictionary<string, string> found = new(StringComparer.Ordinal);
        ContentFileFinder finder = new(content);
        IReadOnlyList<string> paths = finder.Find([ClipFile.Extension]);
        foreach (string path in paths)
        {
            string fullPath = content.GetSourcePath(path);
            ClipFile? clip = Read(fullPath, FormatsJsonContext.Default.ClipFile);
            if (clip is not null && clip.Source.Length > 0)
            {
                found.TryAdd(clip.Source, path);
            }
        }

        return found;
    }

    /// <summary>The skeleton as the game reads it, or null when it can't be read as one.</summary>
    private static SkeletonFile? ReadSkeleton(string fullPath, string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(fullPath);
            return SkeletonFile.Read(stream, path);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is JsonException || exception is InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>The file, or null when it can't be read as one.</summary>
    private static T? Read<T>(string fullPath, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo)
        where T : class
    {
        try
        {
            using FileStream stream = File.OpenRead(fullPath);
            return JsonSerializer.Deserialize(stream, typeInfo);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}
