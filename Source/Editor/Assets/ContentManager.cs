using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Straylight.Engine.Services.Resources;
using Straylight.Tools.Builder.Formats;

namespace Straylight.Editor.Assets;

/// <summary>Reads content as JSON files from disk, caching each by its full path.</summary>
public sealed class ContentManager : IContentManager
{
    private static readonly string ParentPrefix = ".." + Path.DirectorySeparatorChar;

    private readonly Dictionary<string, object> _loaded;
    private readonly ContentBuildManifest? _manifest;
    private readonly ConcurrentDictionary<string, string> _fullPaths = new(StringComparer.Ordinal);

    private readonly string? _source;

    public ContentManager(string rootDirectory)
        : this(rootDirectory, null)
    {
    }

    /// <summary>
    /// Over built content whose game files come from <paramref name="sourceDirectory"/>, where every write, move and delete of a file that
    /// is not the engine's goes too, as when the build manifest names no folder of the game's, which copies its content as it is.
    /// </summary>
    public ContentManager(string rootDirectory, string? sourceDirectory)
    {
        string fullRoot = Path.GetFullPath(rootDirectory);
        RootDirectory = Path.TrimEndingDirectorySeparator(fullRoot);
        if (sourceDirectory is not null)
        {
            string fullSource = Path.GetFullPath(sourceDirectory);
            _source = Path.TrimEndingDirectorySeparator(fullSource);
            if (PathComparer.Equals(_source, RootDirectory))
            {
                _source = null;
            }
        }

        _loaded = new Dictionary<string, object>(PathComparer);
        _manifest = ContentBuildManifest.Find(RootDirectory);
    }

    /// <summary>Compares full paths as the file system does: ignoring case on Windows.</summary>
    internal static readonly StringComparison PathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static StringComparer PathComparer { get; } = StringComparer.FromComparison(PathComparison);

    internal static bool ContainsPath(string root, string path)
    {
        root = Path.TrimEndingDirectorySeparator(root);
        return PathComparer.Equals(root, path)
            || (path.Length > root.Length && path[root.Length] == Path.DirectorySeparatorChar && path.StartsWith(root, PathComparison));
    }

    public event Action<string>? Changed;

    public string RootDirectory { get; }

    public T Load<T>(string path, JsonTypeInfo<T> typeInfo)
        where T : class
    {
        string fullPath = GetFullPath(path);
        if (_loaded.TryGetValue(fullPath, out object? loaded))
        {
            if (loaded is T existing)
            {
                return existing;
            }

            throw new InvalidOperationException($"{path} is already loaded as {loaded.GetType().Name}, not {typeof(T).Name}.");
        }

        T content = Read(fullPath, path, typeInfo);
        _loaded.Add(fullPath, content);
        return content;
    }

    public bool Unload(string path)
    {
        string fullPath = GetFullPath(path);
        return _loaded.Remove(fullPath);
    }

    public void NotifyChanged(string path)
    {
        string fullPath = GetFullPath(path);
        _loaded.Remove(fullPath);
        Changed?.Invoke(fullPath);
    }

    public void Write(string path, byte[] contents)
    {
        string fullPath = GetFullPath(path);
        string? sourcePath = FindSourcePath(fullPath);
        if (sourcePath is not null)
        {
            WriteFile(sourcePath, contents, "source");
        }

        WriteFile(fullPath, contents, "built");
        NotifyChanged(path);
    }

    public void CreateFolder(string path)
    {
        string fullPath = GetFullPath(path);
        string? sourcePath = FindSourcePath(fullPath);
        if (sourcePath is not null)
        {
            Directory.CreateDirectory(sourcePath);
        }

        Directory.CreateDirectory(fullPath);
    }

    public void Delete(string path)
    {
        string fullPath = GetFullPath(path);
        string? sourcePath = FindSourcePath(fullPath);
        List<string> files = ListFiles(fullPath);
        if (sourcePath is not null)
        {
            DeleteEntry(sourcePath);
        }

        DeleteEntry(fullPath);
        ReportChanged(files);
    }

    public void Move(string path, string newPath)
    {
        string fullPath = GetFullPath(path);
        string newFullPath = GetFullPath(newPath);
        string? sourcePath = FindSourcePath(fullPath);
        string? newSourcePath = FindSourcePath(newFullPath);
        List<string> files = ListFiles(fullPath);
        if (sourcePath is not null && newSourcePath is not null)
        {
            MoveEntry(sourcePath, newSourcePath);
        }

        MoveEntry(fullPath, newFullPath);
        List<string> moved = ListFiles(newFullPath);
        ReportChanged(files);
        ReportChanged(moved);
    }

    /// <summary>The full path of a content path; remembered, as renderers ask for the same paths every frame.</summary>
    public string GetFullPath(string path)
    {
        if (_fullPaths.TryGetValue(path, out string? known))
        {
            return known;
        }

        string fullPath = ResolveFullPath(path);
        _fullPaths.TryAdd(path, fullPath);
        return fullPath;
    }

    private string ResolveFullPath(string path)
    {
        string combined = Path.Combine(RootDirectory, path);
        string fullPath = Path.GetFullPath(combined);
        string relative = Path.GetRelativePath(RootDirectory, fullPath);
        bool outside = Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(ParentPrefix, StringComparison.Ordinal);
        if (outside)
        {
            throw new ArgumentException($"{path} is outside the content folder {RootDirectory}.", nameof(path));
        }

        return fullPath;
    }

    /// <summary>The file, or every file in the folder, at the full path; none when nothing is there.</summary>
    private static List<string> ListFiles(string fullPath)
    {
        if (File.Exists(fullPath))
        {
            return [fullPath];
        }

        if (Directory.Exists(fullPath))
        {
            return [.. Directory.EnumerateFiles(fullPath, "*", SearchOption.AllDirectories)];
        }

        return [];
    }

    private void ReportChanged(List<string> fullPaths)
    {
        foreach (string fullPath in fullPaths)
        {
            _loaded.Remove(fullPath);
            Changed?.Invoke(fullPath);
        }
    }

    private static void DeleteEntry(string fullPath)
    {
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
        else if (Directory.Exists(fullPath))
        {
            Directory.Delete(fullPath, recursive: true);
        }
    }

    private static void MoveEntry(string fullPath, string newFullPath)
    {
        string? folder = Path.GetDirectoryName(newFullPath);
        if (folder is not null)
        {
            Directory.CreateDirectory(folder);
        }

        if (File.Exists(fullPath))
        {
            File.Move(fullPath, newFullPath);
        }
        else if (Directory.Exists(fullPath))
        {
            Directory.Move(fullPath, newFullPath);
        }
    }

    private static void WriteFile(string fullPath, byte[] contents, string destination)
    {
        try
        {
            string? folder = Path.GetDirectoryName(fullPath);
            if (folder is not null)
            {
                Directory.CreateDirectory(folder);
            }

            SafeFile.Write(fullPath, contents);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new IOException("Can't write " + destination + " file " + fullPath + ": " + exception.Message, exception);
        }
    }

    public string GetSourcePath(string path)
    {
        string fullPath = GetFullPath(path);
        return FindSourcePath(fullPath) ?? fullPath;
    }

    /// <summary>
    /// The source file a built file comes from: in the game source folder the build manifest names that holds it, else in the source
    /// folder given, unless it is the engine's.
    /// </summary>
    private string? FindSourcePath(string fullPath)
    {
        if (_manifest is not null)
        {
            foreach (ContentBuildFolder folder in _manifest.Folders)
            {
                string relative = Path.GetRelativePath(folder.Output, fullPath);
                bool outside = Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(ParentPrefix, StringComparison.Ordinal);
                if (outside)
                {
                    continue;
                }

                if (folder.Engine)
                {
                    return null;
                }

                return Path.Combine(folder.Source, relative);
            }
        }

        if (_source is null)
        {
            return null;
        }

        string inRoot = Path.GetRelativePath(RootDirectory, fullPath);
        bool outsideRoot = Path.IsPathRooted(inRoot) || inRoot == ".." || inRoot.StartsWith(ParentPrefix, StringComparison.Ordinal);
        if (outsideRoot || IsEngineFolder(inRoot))
        {
            return null;
        }

        return Path.Combine(_source, inRoot);
    }

    /// <summary>Whether a path under the content root is in the engine's, an extension's or a kit's folder, which the game doesn't own.</summary>
    private static bool IsEngineFolder(string relative)
    {
        string[] folders = new string[] { "Engine", "Extensions", "Kits" };
        for (int i = 0; i < folders.Length; i++)
        {
            string folder = folders[i];
            if (relative.Length >= folder.Length && relative.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
            {
                if (relative.Length == folder.Length || relative[folder.Length] == Path.DirectorySeparatorChar || relative[folder.Length] == '/')
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static T Read<T>(string fullPath, string path, JsonTypeInfo<T> typeInfo)
        where T : class
    {
        using FileStream stream = File.OpenRead(fullPath);
        T? content;
        try
        {
            content = JsonSerializer.Deserialize(stream, typeInfo);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new InvalidDataException($"{path}: {exception.Message}", exception);
        }

        if (content is null)
        {
            throw new InvalidDataException($"{path} holds null instead of a {typeof(T).Name}.");
        }

        return content;
    }
}
