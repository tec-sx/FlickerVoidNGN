using FlickerVoid.Tools.Builder.Textures;

namespace FlickerVoid.Tools.Builder.Importing;

/// <summary>One file's import: where its source is, and what it reads and writes, which the build cache records.</summary>
public sealed class AssetImportContext
{
    private readonly string _sourceDirectory;
    private readonly string _outputDirectory;
    private readonly HashSet<string> _dependencies = new(StringComparer.Ordinal);
    private readonly HashSet<string> _outputs = new(StringComparer.Ordinal);

    public AssetImportContext(string sourceDirectory, string outputDirectory, string sourcePath)
    {
        _sourceDirectory = sourceDirectory;
        _outputDirectory = outputDirectory;
        SourcePath = sourcePath;
        SourceFullPath = AssetPaths.ToFullPath(sourceDirectory, sourcePath);
        string cacheFolder = Path.Combine(outputDirectory, TextureCacheFolder);
        Textures = new TextureCache(cacheFolder);
    }

    /// <summary>The hidden folder of the output that keeps compressed textures by what they were made from.</summary>
    public const string TextureCacheFolder = ".texture-cache";

    /// <summary>Compresses textures, reading those made before from the output's cache.</summary>
    public TextureCache Textures { get; }

    /// <summary>The source file's path under the source folder, with forward slashes.</summary>
    public string SourcePath { get; }

    public string SourceFullPath { get; }

    /// <summary>Paths under the source folder of the files the import read besides its source, and full paths of those outside it.</summary>
    public IReadOnlyCollection<string> Dependencies => _dependencies;

    /// <summary>Paths under the output folder of the files the import wrote.</summary>
    public IReadOnlyCollection<string> Outputs => _outputs;

    /// <summary>Records a file the import reads besides its source, so the file is built again when it changes.</summary>
    public void AddDependency(string fullPath)
    {
        string path = AssetPaths.ToRelativePath(_sourceDirectory, fullPath);
        _dependencies.Add(path);
    }

    /// <summary>Marks a dependency on every source file of a kind, by its extension after the mark.</summary>
    public const string EveryMarker = "*";

    /// <summary>Records that the import reads every source file of the kind, such as the compression presets, so one added or removed builds it again.</summary>
    public void AddDependencyOnEvery(string extension)
    {
        _dependencies.Add(EveryMarker + extension);
    }

    /// <summary>Records a file outside the source folder that the import reads, such as an engine shader a game's master includes.</summary>
    public void AddEngineDependency(string fullPath)
    {
        string path = Path.GetFullPath(fullPath);
        _dependencies.Add(path);
    }

    /// <summary>The full path of a file the source names by its path under the source folder, such as the model a clip is cut from; a path in another case than the file's throws.</summary>
    public string GetSourceFullPath(string path)
    {
        AssetPaths.CheckCase(_sourceDirectory, path);
        return AssetPaths.ToFullPath(_sourceDirectory, path);
    }

    /// <summary>Whether the file is in the source folder.</summary>
    public bool IsSource(string fullPath)
    {
        string relativePath = Path.GetRelativePath(_sourceDirectory, fullPath);
        bool outside = relativePath == ".." || relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        return !outside && !Path.IsPathRooted(relativePath);
    }

    /// <summary>Records an output file and returns its full path, creating its folder.</summary>
    public string GetOutputPath(string path)
    {
        string fullPath = AssetPaths.ToFullPath(_outputDirectory, path);
        string relativePath = AssetPaths.ToRelativePath(_outputDirectory, fullPath);
        string folder = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(folder);
        _outputs.Add(relativePath);
        return fullPath;
    }
}
