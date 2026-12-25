using Straylight.Tools.Builder.Caching;
using Straylight.Tools.Builder.Importing;
using Straylight.Tools.Builder.Textures;

namespace Straylight.Tools.Builder;

/// <summary>
/// Builds a source content folder into an output folder: each file goes through the first importer that takes its extension,
/// or is copied, and files whose inputs haven't changed since the last build are skipped. Hidden and Blender files are left out.
/// </summary>
public sealed class AssetBuilder(IReadOnlyList<IAssetImporter> importers)
{
    private const string BlenderExtension = ".blend";
    private const string LockFileName = ".build-lock";
    private const int WaitMilliseconds = 50;
    private const int MostWaitMilliseconds = 600_000;

    private readonly CopyImporter _copy = new();

    /// <summary>Builds the folder; <paramref name="building"/> hears each file before it is built, with how many of the files to build came before it and how many there are.</summary>
    public BuildReport Build(string sourceDirectory, string outputDirectory, BuildProgress? building = null)
    {
        string source = Path.GetFullPath(sourceDirectory);
        string output = Path.GetFullPath(outputDirectory);
        string outputUnderSource = Path.GetRelativePath(source, output);
        bool outside = outputUnderSource.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(outputUnderSource);
        if (!outside)
        {
            throw new ArgumentException($"The output folder {output} can't be inside the source folder {source}.", nameof(outputDirectory));
        }

        using FileStream alone = TakeAlone(output);
        BuildCache cache = BuildCache.Load(output);
        List<string> built = [];
        List<string> skipped = [];
        List<BuildFailure> failed = [];

        List<string> sourcePaths = FindSources(source);
        List<(string Path, IAssetImporter Importer, BuildCacheEntry? Previous)> stale = [];
        foreach (string path in sourcePaths)
        {
            IAssetImporter importer = FindImporter(path);
            cache.Entries.TryGetValue(path, out BuildCacheEntry? previous);
            if (IsUpToDate(previous, importer, source, output, path, sourcePaths))
            {
                skipped.Add(path);
            }
            else
            {
                stale.Add((path, importer, previous));
            }
        }

        for (int index = 0; index < stale.Count; index++)
        {
            (string path, IAssetImporter importer, BuildCacheEntry? previous) = stale[index];
            building?.Invoke(path, index, stale.Count);
            BuildFailure? failure = BuildFile(importer, previous, source, output, path, cache, sourcePaths);
            if (failure is null)
            {
                built.Add(path);
            }
            else
            {
                failed.Add(failure);
            }
        }

        List<string> removed = RemoveDeleted(cache, sourcePaths, output);
        cache.Save();
        if (stale.Count > 0)
        {
            string textureCache = Path.Combine(output, AssetImportContext.TextureCacheFolder);
            TextureCache.Prune(textureCache, DateTime.UtcNow);
        }

        return new BuildReport(built, skipped, failed, removed);
    }

    /// <summary>Waits until no other builder builds into the folder, and holds it until the file is closed.</summary>
    private static FileStream TakeAlone(string output)
    {
        Directory.CreateDirectory(output);
        string path = Path.Combine(output, LockFileName);
        int waited = 0;
        while (true)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (waited < MostWaitMilliseconds)
            {
                Thread.Sleep(WaitMilliseconds);
                waited += WaitMilliseconds;
            }
        }
    }

    /// <summary>
    /// Files and folders whose names start with a dot (the schemas, the editor's import sources) are not content, nor are Blender
    /// files and their backups (Van.blend, Van.blend1), which sit beside the creations made from them.
    /// </summary>
    private static bool IsLeftOut(string path)
    {
        string[] names = path.Split('/');
        if (names.Any(static name => name.StartsWith('.')))
        {
            return true;
        }

        string extension = Path.GetExtension(path);
        if (!extension.StartsWith(BlenderExtension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string backup = extension[BlenderExtension.Length..];
        return backup.All(char.IsAsciiDigit);
    }

    private static List<string> FindSources(string source)
    {
        List<string> paths = [];
        if (!Directory.Exists(source))
        {
            return paths;
        }

        foreach (string fullPath in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string path = AssetPaths.ToRelativePath(source, fullPath);
            if (IsLeftOut(path))
            {
                continue;
            }

            paths.Add(path);
        }

        paths.Sort(StringComparer.Ordinal);
        return paths;
    }

    private static bool IsUpToDate(BuildCacheEntry? previous, IAssetImporter importer, string source, string output, string path, List<string> sources)
    {
        if (previous is null || previous.Importer != importer.Name)
        {
            return false;
        }

        foreach (string outputPath in previous.Outputs)
        {
            string fullPath = AssetPaths.ToFullPath(output, outputPath);
            if (!File.Exists(fullPath))
            {
                return false;
            }
        }

        string hash = BuildCache.ComputeHash(importer, source, path, previous.Dependencies, sources);
        return hash == previous.Hash;
    }

    /// <summary>Imports one file; a failure keeps its last outputs and leaves it to be built again next time.</summary>
    private static BuildFailure? BuildFile(IAssetImporter importer, BuildCacheEntry? previous, string source, string output, string path, BuildCache cache, List<string> sources)
    {
        AssetImportContext context = new(source, output, path);
        try
        {
            importer.Import(context);
        }
        catch (Exception exception)
        {
            // Keeps what it wrote listed, so its outputs are still removed if the source is deleted.
            IEnumerable<string> previousOutputs = previous?.Outputs ?? [];
            List<string> written = [.. previousOutputs.Union(context.Outputs, StringComparer.Ordinal)];
            IReadOnlyList<string> previousDependencies = previous?.Dependencies ?? [];
            BuildCacheEntry retry = new(importer.Name, string.Empty, previousDependencies, written);
            cache.Set(path, retry);
            return new BuildFailure(path, exception.Message);
        }

        if (previous is not null)
        {
            IEnumerable<string> stale = previous.Outputs.Except(context.Outputs, StringComparer.Ordinal);
            DeleteOutputs(output, stale);
        }

        List<string> dependencies = [.. context.Dependencies.Order(StringComparer.Ordinal)];
        List<string> outputs = [.. context.Outputs.Order(StringComparer.Ordinal)];
        string hash = BuildCache.ComputeHash(importer, source, path, dependencies, sources);
        BuildCacheEntry entry = new(importer.Name, hash, dependencies, outputs);
        cache.Set(path, entry);
        return null;
    }

    private static List<string> RemoveDeleted(BuildCache cache, List<string> sourcePaths, string output)
    {
        HashSet<string> present = new(sourcePaths, StringComparer.Ordinal);
        List<string> removed = [.. cache.Entries.Keys.Where(path => !present.Contains(path)).Order(StringComparer.Ordinal)];
        List<string> orphans = [];
        foreach (string path in removed)
        {
            BuildCacheEntry entry = cache.Entries[path];
            orphans.AddRange(entry.Outputs);
            cache.Remove(path);
        }

        // A renamed source may make the outputs its old name made, so only outputs no current source makes go.
        HashSet<string> current = [.. cache.Entries.Values.SelectMany(static entry => entry.Outputs)];
        IEnumerable<string> stale = orphans.Where(outputPath => !current.Contains(outputPath));
        DeleteOutputs(output, stale);
        return removed;
    }

    private static void DeleteOutputs(string output, IEnumerable<string> outputs)
    {
        foreach (string outputPath in outputs)
        {
            string fullPath = AssetPaths.ToFullPath(output, outputPath);
            File.Delete(fullPath);
        }
    }

    private IAssetImporter FindImporter(string path)
    {
        foreach (IAssetImporter importer in importers)
        {
            foreach (string extension in importer.Extensions)
            {
                if (path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                {
                    return importer;
                }
            }
        }

        return _copy;
    }
}
