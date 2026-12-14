using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Localization;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Saves;
using FlickerVoid.EngineLegacy.Runtime.Scenes;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Runtime.Content;

/// <summary>
/// Reads every text content file of a source folder as the game reads it, and lists what would fail or go unfound while playing:
/// files that can't be read, components no module registers, content files named that the folder lacks or of a kind their property
/// doesn't take, entities named that their scene lacks, names or save ids two entities of a scene share, texts without a key, keys
/// given to two texts, translations of keys no text has, and what modules check of their own (an asset's <see cref="ICheckedContent.Check"/>,
/// the entity checks of <see cref="ContentSchemas.EntityChecks"/>). Games' tests run it.
/// </summary>
public sealed class ContentCheck
{
    /// <summary>Content files may hold comments and trailing commas, as the game's readers skip them.</summary>
    /// <summary>The folder of the built content that holds the engine's own, which content may name.</summary>
    public const string EngineFolder = "Engine";

    /// <summary>Where problems of the texts written in code are reported, as their path.</summary>
    public const string CodePath = "(code)";

    private static readonly JsonDocumentOptions ParseOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly Game _game;
    private readonly string _folder;
    private readonly string _root;
    private readonly EntityTemplates _templates;
    private readonly List<ContentProblem> _problems = [];
    private readonly Dictionary<string, KeyedText> _texts = new(StringComparer.Ordinal);
    private readonly List<(string Path, StringTable Table)> _translations = [];
    private readonly ContentWalker _walker;
    private string _path = "";

    private ContentCheck(Game game, string folder)
    {
        _game = game;
        _folder = Path.GetFullPath(folder);
        _root = _folder + Path.DirectorySeparatorChar;
        ContentManager content = new(_folder);
        _templates = new EntityTemplates(content, game.Spawner);
        Visitor visitor = new(this);
        _walker = new ContentWalker(visitor);
    }

    /// <summary>The problems of the folder's scenes, templates, data assets, tables and the kinds of files modules add to <see cref="Game.Schemas"/>, in path order; hidden files and folders are skipped.</summary>
    public static IReadOnlyList<ContentProblem> Run(Game game, string folder)
    {
        ContentCheck check = new(game, folder);
        List<string> paths = [];
        foreach (string fullPath in Directory.EnumerateFiles(check._folder, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(check._folder, fullPath);
            string path = relative.Replace('\\', '/');
            if (!IsHidden(path))
            {
                paths.Add(path);
            }
        }

        paths.Sort(StringComparer.Ordinal);
        check.CheckDeclaredTexts();
        foreach (string path in paths)
        {
            check.CheckFile(path);
        }

        check.CheckTranslations();
        return check._problems;
    }

    private static bool IsHidden(string path)
    {
        foreach (string part in path.Split('/'))
        {
            if (part.StartsWith('.'))
            {
                return true;
            }
        }

        return false;
    }

    private void CheckFile(string path)
    {
        _path = path;
        string extension = Path.GetExtension(path);
        switch (extension)
        {
            case SceneData.Extension:
                CheckScene();
                break;
            case EntityTemplates.Extension:
                CheckTemplate();
                break;
            case DataAssets.AssetExtension:
                CheckAsset();
                break;
            case DataAssets.TableExtension:
                CheckTable();
                break;
            case StringTable.Extension:
                CheckStrings();
                break;
            default:
                if (_game.Data.IsAssetFile(path))
                {
                    CheckAsset();
                }
                else if (_game.Schemas.Files.TryGetValue(extension, out Func<JsonTypeInfo>? typeInfo))
                {
                    JsonTypeInfo fileType = typeInfo();
                    CheckValue(fileType);
                }

                break;
        }
    }

    private void CheckScene()
    {
        if (Parse() is not { } file || Read(file, RuntimeJsonContext.Default.SceneData, null) is not SceneData scene)
        {
            return;
        }

        HashSet<string> names = [];
        foreach (EntityData entity in scene.Entities)
        {
            if (entity.Name.Length > 0 && !names.Add(entity.Name))
            {
                Report($"Two entities are named {entity.Name}; what names an entity finds the first.");
            }
        }

        HashSet<string> ids = [];
        foreach (EntityData data in scene.Entities)
        {
            if (Expand(data) is not { } entity)
            {
                continue;
            }

            if (entity.Parent is { Length: > 0 } parent && !names.Contains(parent))
            {
                Report($"{entity.Name} is nested under {parent}, which the scene lacks.");
            }

            RunEntityChecks(entity.Name, entity.Components);
            foreach ((string name, JsonElement value) in entity.Components)
            {
                string subject = $"{entity.Name}'s {name}";
                if (CheckComponent(subject, name, value) is not { } component)
                {
                    continue;
                }

                CheckEntityReferences(subject, component, value, names);
                if (component.TypeInfo.Type == typeof(Saveable))
                {
                    CheckSaveId(value, ids);
                }
            }
        }
    }

    /// <summary>The entity with its template's components under its own, or null, reported, when the template can't be found or read.</summary>
    private EntityData? Expand(EntityData entity)
    {
        if (entity.Template is not { } template)
        {
            return entity;
        }

        if (!CheckNamedFile(template, $"{entity.Name}'s template", [EntityTemplates.Extension]))
        {
            return null;
        }

        try
        {
            return _templates.Expand(entity);
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException or IOException or ArgumentException)
        {
            Report($"{entity.Name}'s template {template} can't be read: {exception.Message}");
            return null;
        }
    }

    private void CheckTemplate()
    {
        if (Parse() is not { } file || Read(file, RuntimeJsonContext.Default.EntityTemplateFile, null) is not EntityTemplateFile template)
        {
            return;
        }

        if (template.Base is { } under)
        {
            CheckNamedFile(under, "base", [EntityTemplates.Extension]);
        }

        foreach ((string name, JsonElement value) in template.Components)
        {
            CheckComponent(name, name, value);
        }

        RunEntityChecks("The template", template.Components);
    }

    /// <summary>The component's registration, or null, reported, when no module registers it or its value can't be read; checks the files it names.</summary>
    private SceneComponent? CheckComponent(string subject, string name, JsonElement value)
    {
        SceneComponent? component = FindComponent(name);
        if (component is null)
        {
            Report($"No module registers {subject}.");
            return null;
        }

        if (Read(value, component.TypeInfo, subject) is null)
        {
            return null;
        }

        CheckFiles(component.TypeInfo, value, subject);
        return component;
    }

    private void CheckEntityReferences(string subject, SceneComponent component, JsonElement value, HashSet<string> names)
    {
        foreach (string target in EntityReferences.Find(component.TypeInfo, value))
        {
            if (!names.Contains(target))
            {
                Report($"{subject} names {target}, which the scene lacks.");
            }
        }
    }

    private void CheckSaveId(JsonElement value, HashSet<string> ids)
    {
        Saveable saveable = value.Deserialize(RuntimeJsonContext.Default.Saveable);
        if (saveable.Id.Length > 0 && !ids.Add(saveable.Id))
        {
            Report($"Two entities are saved as {saveable.Id}; a save keeps one of them.");
        }
    }

    private void RunEntityChecks(string subject, IReadOnlyDictionary<string, JsonElement> components)
    {
        List<string> problems = [];
        foreach (EntityCheck check in _game.Schemas.EntityChecks)
        {
            check(components, problems);
        }

        foreach (string problem in problems)
        {
            Report($"{subject}: {problem}");
        }
    }

    private SceneComponent? FindComponent(string name)
    {
        foreach (SceneComponent component in _game.Spawner.Components)
        {
            if (component.Name == name)
            {
                return component;
            }
        }

        return null;
    }

    private void CheckAsset()
    {
        if (ParseObject() is not { } file)
        {
            return;
        }

        JsonObject node = JsonObject.Create(file)!;
        object asset;
        try
        {
            asset = _game.Data.ReadAsset(_path, node);
        }
        catch (InvalidDataException exception)
        {
            Report(exception.Message);
            return;
        }

        Type type = asset.GetType();
        JsonTypeInfo typeInfo = _game.Data.Options.GetTypeInfo(type);
        CheckFiles(typeInfo, file, "");
        CheckItself(asset);
    }

    private void CheckTable()
    {
        if (ParseObject() is not { } file)
        {
            return;
        }

        JsonObject node = JsonObject.Create(file)!;
        Type type;
        try
        {
            _game.Data.ReadRows(_path, node, out type);
        }
        catch (InvalidDataException exception)
        {
            Report(exception.Message);
            return;
        }

        JsonTypeInfo typeInfo = _game.Data.Options.GetTypeInfo(type);
        if (!file.TryGetProperty("rows", out JsonElement rows) || rows.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (JsonProperty row in rows.EnumerateObject())
        {
            CheckFiles(typeInfo, row.Value, $"row {row.Name}");
        }
    }

    private void CheckValue(JsonTypeInfo typeInfo)
    {
        if (Parse() is not { } file || Read(file, typeInfo, null) is not { } value)
        {
            return;
        }

        CheckFiles(typeInfo, file, "");
        CheckItself(value);
    }

    /// <summary>Reports the mistakes a value that checks itself finds in itself.</summary>
    private void CheckItself(object value)
    {
        if (value is not ICheckedContent checkedValue)
        {
            return;
        }

        List<string> problems = [];
        checkedValue.Check(problems);
        foreach (string problem in problems)
        {
            Report(problem);
        }
    }

    private void CheckStrings()
    {
        if (Parse() is not { } file || Read(file, RuntimeJsonContext.Default.StringTable, null) is not StringTable table)
        {
            return;
        }

        if (table.Culture.Length == 0)
        {
            Report("It names no culture to translate into.");
            return;
        }

        _translations.Add((_path, table));
    }

    private void CheckText(string key, string text, string at)
    {
        if (key.Length == 0)
        {
            if (text.Length > 0)
            {
                Report($"{at} has no key, so it can't be translated.");
            }

            return;
        }

        if (!_texts.TryGetValue(key, out KeyedText keyed))
        {
            _texts.Add(key, new KeyedText(text, _path));
        }
        else if (keyed.Text != text)
        {
            Report($"{at} is keyed {key}, which {keyed.Path} gives to another text: {keyed.Text}");
        }
    }

    private void CheckDeclaredTexts()
    {
        _path = CodePath;
        foreach (LocalizedText text in _game.Localization.Declared)
        {
            CheckText(text.Key, text.Text, $"The text {text.Text}");
        }
    }

    private void CheckTranslations()
    {
        foreach ((string path, StringTable table) in _translations)
        {
            _path = path;
            foreach (string key in table.Texts.Keys)
            {
                if (!_texts.ContainsKey(key))
                {
                    Report($"It translates {key}, which no text has.");
                }
            }
        }
    }

    /// <summary>The file as JSON, or null, reported, when it isn't.</summary>
    private JsonElement? Parse()
    {
        string fullPath = Path.Combine(_folder, _path);
        byte[] bytes = File.ReadAllBytes(fullPath);
        try
        {
            using JsonDocument document = JsonDocument.Parse(bytes, ParseOptions);
            return document.RootElement.Clone();
        }
        catch (JsonException exception)
        {
            Report($"It can't be read: {exception.Message}");
            return null;
        }
    }

    private JsonElement? ParseObject()
    {
        if (Parse() is not { } file)
        {
            return null;
        }

        if (file.ValueKind != JsonValueKind.Object)
        {
            Report("It holds no object.");
            return null;
        }

        return file;
    }

    /// <summary>The value as the type, or null, reported as <paramref name="subject"/>'s or else the file's, when it can't be read.</summary>
    private object? Read(JsonElement value, JsonTypeInfo typeInfo, string? subject)
    {
        try
        {
            return value.Deserialize(typeInfo);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException)
        {
            if (subject is null)
            {
                Report($"It can't be read: {exception.Message}");
            }
            else
            {
                Report($"{subject} can't be read: {exception.Message}");
            }

            return null;
        }
    }

    /// <summary>Checks every content file and text the value names, at any depth, through the properties marked <see cref="ContentFileAttribute"/>.</summary>
    private void CheckFiles(JsonTypeInfo typeInfo, JsonElement value, string at) => _walker.Walk(typeInfo, value, at);

    /// <summary>Checks a file a value names as <see cref="CheckNamedFile(string, string, IReadOnlyList{string})"/> does, and that a data file holds the type the value takes.</summary>
    private void CheckNamedFile(string file, string at, ContentFileAttribute wanted)
    {
        if (!CheckNamedFile(file, at, wanted.Extensions) || file.Length == 0 || wanted.DataType is not { } dataType)
        {
            return;
        }

        string combined = Path.Combine(_folder, file);
        if (!file.EndsWith(".fvdata", StringComparison.OrdinalIgnoreCase) || !File.Exists(combined))
        {
            return;
        }

        string? found = DataFileType.Read(combined);
        if (string.Equals(found, dataType, StringComparison.Ordinal))
        {
            return;
        }

        Report($"{at} names {file}, a {found ?? "untyped"} data asset, where a {dataType} goes.");
    }

    /// <summary>Whether the file is in the folder with one of the extensions, when any are given; reported when it isn't, and never for an empty name.</summary>
    private bool CheckNamedFile(string file, string at, IReadOnlyList<string> extensions)
    {
        if (file.Length == 0)
        {
            return true;
        }

        string combined = Path.Combine(_folder, file);
        string fullPath = Path.GetFullPath(combined);
        bool inFolder = fullPath.StartsWith(_root, StringComparison.Ordinal) && File.Exists(fullPath);
        if (!inFolder && !IsEngineContent(file))
        {
            Report($"{at} names {file}, which isn't in the content folder.");
            return false;
        }

        string extension = Path.GetExtension(file);
        if (extensions.Count > 0 && !extensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            string kinds = string.Join(" or ", extensions);
            Report($"{at} names {file}, which isn't a {kinds} file.");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Whether the file is the engine's own content (<c>Engine/Rendering/Masters/Painted.fvmaster</c>), which the content build
    /// puts under <see cref="EngineFolder"/> beside the program rather than in a game's source folder, named by its source as the
    /// game's own content is (<c>Engine/Rendering/Reflections/Quarry.jpg</c>, built as <c>Quarry.dds</c>).
    /// </summary>
    private static bool IsEngineContent(string file)
    {
        if (!file.StartsWith(EngineFolder + "/", StringComparison.Ordinal))
        {
            return false;
        }

        string built = Path.Combine(AppContext.BaseDirectory, "Content", file);
        if (File.Exists(built))
        {
            return true;
        }

        // A source the build turns into a file of another kind (an image into a .dds) is named by its source.
        string folder = Path.GetDirectoryName(built)!;
        if (!Directory.Exists(folder))
        {
            return false;
        }

        string pattern = Path.GetFileNameWithoutExtension(built) + ".*";
        return Directory.EnumerateFiles(folder, pattern).Any();
    }

    private void Report(string message)
    {
        ContentProblem problem = new(_path, message);
        _problems.Add(problem);
    }

    /// <summary>Checks what the walker finds: the files named and the texts' keys.</summary>
    private sealed class Visitor(ContentCheck check) : IContentVisitor
    {
        public void VisitFile(string file, string at, ContentFileAttribute wanted) => check.CheckNamedFile(file, at, wanted);

        public void VisitTag(string tag, string at)
        {
        }

        public void VisitText(LocalizedText text, string at) => check.CheckText(text.Key, text.Text, at);
    }

    /// <summary>The first text given a key, and the file that gives it.</summary>
    private readonly record struct KeyedText(string Text, string Path);
}
