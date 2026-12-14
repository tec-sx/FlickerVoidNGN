using System.Text.Json;

using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EditorLegacy.Assets.References;

/// <summary>
/// What every file of the project names and what names it: the content files (the game's, and the engine's when the build names
/// them) read as the game reads them (<see cref="ContentNames"/>), with tags resolved to the data assets whose id they are, the
/// project's code by the content paths it writes, and models by the files beside them. It keeps up as files change.
/// </summary>
public sealed class ReferenceIndex : IDisposable
{
    private readonly IContentManager _content;
    private readonly Func<Game> _game;
    private const string ProjectExtension = ".fvproject";

    private static readonly JsonDocumentOptions ProjectReadOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly string? _codeFolder;
    private readonly Dictionary<string, Named> _files = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _ids = new(StringComparer.Ordinal);
    private Dictionary<string, List<ContentLink>>? _users;
    private List<AssetCatalog> _catalogs = [];
    private string? _projectFile;

    /// <param name="game">The game whose types read the content, asked for on every read, as compiling the project makes another.</param>
    /// <param name="codeFolder">The project's source folder, whose code is listed under <see cref="AssetCatalog.CodePrefix"/>; null for none.</param>
    public ReferenceIndex(IContentManager content, Func<Game> game, string? codeFolder = null)
    {
        _content = content;
        _game = game;
        _codeFolder = codeFolder;
        _content.Changed += HandleChanged;
    }

    /// <summary>Raised after a file was read again, added or removed.</summary>
    public event Action? Changed;

    public bool IsBuilt { get; private set; }

    /// <summary>Reads every file again.</summary>
    public void Build()
    {
        _files.Clear();
        _catalogs = FindCatalogs();
        foreach (AssetCatalog catalog in _catalogs)
        {
            IReadOnlyList<AssetEntry> entries = catalog.Find(catalog.Prefix, recursive: true, type: null, text: "");
            foreach (AssetEntry entry in entries.SelectMany(static entry => entry.Owned.Prepend(entry)))
            {
                _files[entry.Path] = Read(catalog, entry.Path);
            }
        }

        _projectFile = FindProjectFile();
        if (_projectFile is not null)
        {
            string name = Path.GetFileName(_projectFile);
            _files[name] = ReadProject(_projectFile);
        }

        Reindex();
        IsBuilt = true;
    }

    /// <summary>Whether the project holds the file.</summary>
    public bool Exists(string path) => _files.ContainsKey(path);

    /// <summary>The file's full path on disk, or null when the project holds no folder for it.</summary>
    public string? GetFullPath(string path)
    {
        if (_projectFile is not null && path == Path.GetFileName(_projectFile))
        {
            return _projectFile;
        }

        AssetCatalog? catalog = FindCatalog(path);
        return catalog?.GetFullPath(path);
    }

    /// <summary>The id other content names the data asset by, or null.</summary>
    public string? GetId(string path) => _files.TryGetValue(path, out Named? named) ? named.Content.Id : null;

    /// <summary>What the file names, in the order it names them: files first, then the data assets its tags are the ids of.</summary>
    public IReadOnlyList<ContentLink> GetUses(string path)
    {
        if (!_files.TryGetValue(path, out Named? named))
        {
            return [];
        }

        List<ContentLink> links = [];
        foreach (ContentName file in named.Content.Files)
        {
            links.Add(new ContentLink(path, file.Value, file.Where, named.Kind));
        }

        foreach (ContentName tag in named.Content.Tags)
        {
            if (_ids.TryGetValue(tag.Value, out string? found) && found != path)
            {
                links.Add(new ContentLink(path, found, tag.Where, ContentLinkKind.Id));
            }
        }

        return links;
    }

    /// <summary>What names the file, the file's own name kept when it is missing.</summary>
    public IReadOnlyList<ContentLink> GetUsers(string path)
    {
        _users ??= CollectUsers();
        return _users.TryGetValue(path, out List<ContentLink>? links) ? links : [];
    }

    /// <summary>Reads the file again, or forgets it when it's gone; code and content alike.</summary>
    public void Refresh(string path)
    {
        AssetCatalog? catalog = FindCatalog(path);
        if (catalog is not null && File.Exists(catalog.GetFullPath(path)) && !IsHidden(path))
        {
            _files[path] = Read(catalog, path);
        }
        else if (!_files.Remove(path))
        {
            return;
        }

        Reindex();
        Changed?.Invoke();
    }

    public void Dispose() => _content.Changed -= HandleChanged;

    private void HandleChanged(string fullPath)
    {
        if (!IsBuilt)
        {
            return;
        }

        string relative = Path.GetRelativePath(_content.RootDirectory, fullPath);
        string path = relative.Replace('\\', '/');
        if (path.StartsWith("..", StringComparison.Ordinal))
        {
            return;
        }

        Refresh(path);
    }

    /// <summary>The catalog holding the path: of those whose folder it is in, the deepest, as the game's may hold the engine's.</summary>
    private AssetCatalog? FindCatalog(string path)
    {
        return _catalogs.Where(catalog => catalog.Holds(path)).MaxBy(static catalog => catalog.Prefix.Length);
    }

    private static bool IsHidden(string path) => path.Split('/').Any(static part => part.StartsWith('.'));

    private List<AssetCatalog> FindCatalogs()
    {
        List<AssetCatalog> catalogs = AssetCatalog.ForContent(_content);
        ContentBuildManifest? manifest = ContentBuildManifest.Find(_content.RootDirectory);
        foreach (ContentBuildFolder folder in manifest?.Folders ?? [])
        {
            if (folder.Engine && Directory.Exists(folder.Source))
            {
                string relative = Path.GetRelativePath(_content.RootDirectory, folder.Output);
                string prefix = relative.Replace(Path.DirectorySeparatorChar, '/');
                catalogs.Add(new AssetCatalog(folder.Source, prefix));
            }
        }

        if (_codeFolder is not null && Directory.Exists(_codeFolder))
        {
            catalogs.Add(AssetCatalog.ForCode(_codeFolder));
        }

        return catalogs;
    }

    /// <summary>The project file beside the content's source folder (the built content's, by its manifest), or beside the content; null for none.</summary>
    private string? FindProjectFile()
    {
        List<string> sources = [];
        ContentBuildManifest? manifest = ContentBuildManifest.Find(_content.RootDirectory);
        foreach (ContentBuildFolder folder in manifest?.Folders ?? [])
        {
            if (!folder.Engine)
            {
                sources.Add(folder.Source);
            }
        }

        sources.Add(_content.RootDirectory);
        foreach (string source in sources)
        {
            string trimmed = Path.TrimEndingDirectorySeparator(source);
            string? folder = Path.GetDirectoryName(trimmed);
            if (folder is null || !Directory.Exists(folder))
            {
                continue;
            }

            string? found = Directory.EnumerateFiles(folder, "*" + ProjectExtension).FirstOrDefault();
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The content files a project file names at its top, such as its startup scene, by the property naming each.</summary>
    private static Named ReadProject(string file)
    {
        List<ContentName> found = [];
        try
        {
            byte[] json = File.ReadAllBytes(file);
            using JsonDocument document = JsonDocument.Parse(json, ProjectReadOptions);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Named.Nothing;
            }

            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is { } value && IsContentFile(value))
                {
                    found.Add(new ContentName(value, property.Name));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return Named.Nothing;
        }

        return new Named(new NamedContent(null, found, []), ContentLinkKind.Path);
    }

    /// <summary>Whether a project file's value names a content file of the engine's own kinds, rather than code or a picture beside it.</summary>
    private static bool IsContentFile(string value)
    {
        string extension = Path.GetExtension(value);
        return ContentNames.IsContentPath(value) && extension.StartsWith(".fv", StringComparison.OrdinalIgnoreCase);
    }

    private Named Read(AssetCatalog catalog, string path)
    {
        string extension = Path.GetExtension(path);
        if (catalog.IsCode)
        {
            if (!extension.Equals(".cs", StringComparison.OrdinalIgnoreCase))
            {
                return Named.Nothing;
            }

            string code = ReadText(catalog, path);
            IReadOnlyList<ContentName> written = ContentNames.ReadCode(code);
            return new Named(new NamedContent(null, written, []), ContentLinkKind.Code);
        }

        if (extension.Equals(".glb", StringComparison.OrdinalIgnoreCase) || extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase))
        {
            byte[] model = ReadBytes(catalog, path);
            IReadOnlyList<ContentName> beside = ContentNames.ReadModel(path, model);
            return new Named(new NamedContent(null, beside, []), ContentLinkKind.Import);
        }

        if (!extension.StartsWith(".fv", StringComparison.OrdinalIgnoreCase))
        {
            return Named.Nothing;
        }

        byte[] json = ReadBytes(catalog, path);
        Game game = _game();
        NamedContent content = ContentNames.Read(game, path, json);
        return new Named(content, ContentLinkKind.Path);
    }

    /// <summary>The file's contents as the editor holds them: its unsaved edits, else its source.</summary>
    private byte[] ReadBytes(AssetCatalog catalog, string path)
    {
        try
        {
            if (_content is UnsavedContent unsaved && !catalog.IsCode && unsaved.IsUnsaved(path))
            {
                return unsaved.Read(path);
            }

            return File.ReadAllBytes(catalog.GetFullPath(path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return [];
        }
    }

    private string ReadText(AssetCatalog catalog, string path)
    {
        byte[] bytes = ReadBytes(catalog, path);
        return System.Text.Encoding.UTF8.GetString(bytes);
    }

    private void Reindex()
    {
        _ids.Clear();
        foreach ((string path, Named named) in _files)
        {
            if (named.Content.Id is { } id)
            {
                _ids.TryAdd(id, path);
            }
        }

        _users = null;
    }

    private Dictionary<string, List<ContentLink>> CollectUsers()
    {
        Dictionary<string, List<ContentLink>> users = new(StringComparer.Ordinal);
        foreach (string path in _files.Keys.Order(StringComparer.Ordinal))
        {
            foreach (ContentLink link in GetUses(path))
            {
                if (!users.TryGetValue(link.To, out List<ContentLink>? found))
                {
                    found = [];
                    users.Add(link.To, found);
                }

                found.Add(link);
            }
        }

        return users;
    }

    /// <summary>What a file names, and how its file names are taken.</summary>
    private sealed record Named(NamedContent Content, ContentLinkKind Kind)
    {
        public static Named Nothing { get; } = new(NamedContent.Empty, ContentLinkKind.Path);
    }
}
