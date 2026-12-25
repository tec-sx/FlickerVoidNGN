using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Straylight.Tools.Builder.Importing;

namespace Straylight.Tools.Builder.Caching;

/// <summary>Remembers how each source file was built, in a file in the output folder, so unchanged files are skipped.</summary>
public sealed class BuildCache
{
    /// <summary>The cache file's name in the output folder.</summary>
    public const string FileName = ".build-cache.json";

    private const string MissingFileMarker = "<missing>";

    private readonly string _filePath;
    private readonly Dictionary<string, BuildCacheEntry> _entries;
    private bool _isChanged;

    private BuildCache(string filePath, Dictionary<string, BuildCacheEntry> entries)
    {
        _filePath = filePath;
        _entries = entries;
    }

    public IReadOnlyDictionary<string, BuildCacheEntry> Entries => _entries;

    /// <summary>Reads the cache in <paramref name="outputDirectory"/>; a missing or unreadable one starts empty, so everything builds.</summary>
    public static BuildCache Load(string outputDirectory)
    {
        string filePath = Path.Combine(outputDirectory, FileName);
        Dictionary<string, BuildCacheEntry> entries = new(StringComparer.Ordinal);
        if (File.Exists(filePath))
        {
            try
            {
                string json = File.ReadAllText(filePath);
                BuildCacheData? data = JsonSerializer.Deserialize(json, BuilderJsonContext.Default.BuildCacheData);
                if (data is not null)
                {
                    entries = new Dictionary<string, BuildCacheEntry>(data.Entries, StringComparer.Ordinal);
                }
            }
            catch (JsonException)
            {
                // A damaged cache only costs a full build.
            }
        }

        return new BuildCache(filePath, entries);
    }

    /// <summary>
    /// Hashes the importer, the source and the files it read; a dependency on every file of a kind
    /// (<see cref="AssetImportContext.AddDependencyOnEvery"/>) hashes each of <paramref name="sources"/> of that kind, so a new one
    /// builds the source again.
    /// </summary>
    public static string ComputeHash(IAssetImporter importer, string sourceDirectory, string sourcePath, IEnumerable<string> dependencies, IReadOnlyList<string> sources)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendText(hash, $"{importer.Name}@{importer.Version}");
        AppendFile(hash, sourceDirectory, sourcePath);
        foreach (string dependency in dependencies)
        {
            if (!dependency.StartsWith(AssetImportContext.EveryMarker, StringComparison.Ordinal))
            {
                AppendFile(hash, sourceDirectory, dependency);
                continue;
            }

            AppendText(hash, dependency);
            string extension = dependency[AssetImportContext.EveryMarker.Length..];
            foreach (string source in sources)
            {
                if (source.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                {
                    AppendFile(hash, sourceDirectory, source);
                }
            }
        }

        byte[] digest = hash.GetHashAndReset();
        return Convert.ToHexString(digest);
    }

    public void Set(string sourcePath, BuildCacheEntry entry)
    {
        _entries[sourcePath] = entry;
        _isChanged = true;
    }

    public void Remove(string sourcePath)
    {
        _entries.Remove(sourcePath);
        _isChanged = true;
    }

    /// <summary>Writes the file when anything was built or removed; an untouched one stays as it is for those who copy it.</summary>
    public void Save()
    {
        if (!_isChanged && File.Exists(_filePath))
        {
            return;
        }

        string folder = Path.GetDirectoryName(_filePath)!;
        Directory.CreateDirectory(folder);
        BuildCacheData data = new(_entries);
        string json = JsonSerializer.Serialize(data, BuilderJsonContext.Default.BuildCacheData);
        File.WriteAllText(_filePath, json);
    }

    /// <summary>Hashes a file under the source folder by its path there, or one outside it (the engine's shaders) by its full path.</summary>
    private static void AppendFile(IncrementalHash hash, string sourceDirectory, string path)
    {
        string fullPath = path;
        if (!Path.IsPathRooted(path))
        {
            fullPath = AssetPaths.ToFullPath(sourceDirectory, path);
        }

        if (!File.Exists(fullPath))
        {
            AppendText(hash, $"{path} {MissingFileMarker}");
            return;
        }

        byte[] content = File.ReadAllBytes(fullPath);
        AppendText(hash, $"{path} {content.Length}");
        hash.AppendData(content);
    }

    private static void AppendText(IncrementalHash hash, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text + "\n");
        hash.AppendData(bytes);
    }
}
