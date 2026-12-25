using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Projects;
using Straylight.Editor.Core.Selection;
using Straylight.Editor.Core.Tools;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Game;
using Straylight.Editor.Persistence.Projects;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Scenes;

/// <summary>
/// The scene being edited: its file kept as JSON (<see cref="SceneDocument"/>) and the game that shows it (<see cref="EditorView"/>).
/// Every edit goes through its methods, which record undo steps, raise <see cref="Edited"/> and leave the scene unsaved until it is
/// saved or another scene opens. The view loads the scene again after an edit; a transform being dragged moves in the game at once.
/// </summary>
public sealed class EditorScene : IDisposable
{
    public const string FolderKey = "$folder";
    public const string TemplateKey = "template";
    private const string TransformName = SceneEntity.TransformKey;

    private const string SceneEnvironmentKey = "sceneEnvironment";
    private const string EnvironmentKey = "environment";

    private readonly HashSet<Entity> _hidden = new HashSet<Entity>();
    private readonly Dictionary<string, string> _shownFiles = new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly Dictionary<string, byte[]> _shownBytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
    private string? _environment;
    private float _hour = -1;
    private readonly ILogOutput[] _log;
    private SceneDocument? _document;
    private EditorView _view;
    private GameCode _code;
    private bool _reload = true;
    private string? _alonePath;
    private string _aloneText = string.Empty;

    public EditorScene(EditorProject project, GameCode code, ILogOutput[] log)
    {
        Project = project;
        _code = code;
        _log = log;
        GameSetup setup = code.CreateSetup();
        _view = new EditorView(setup, code.BuiltContent, 64, 64, log);
        History.Changed += HandleHistoryChanged;
    }

    public EditorProject Project { get; }

    /// <summary>The editor's tools: what Greybox adds and picks, and the kinds whose edits show at once.</summary>
    public EditorTools Tools { get; } = EditorTools.CreateDefault();

    /// <summary>The game's code the scene is shown with; <see cref="Reload"/> replaces it.</summary>
    public GameCode Code
    {
        get { return _code; }
    }

    /// <summary>The game's built content, which holds the engine's own files beside the project's.</summary>
    public string BuiltContent
    {
        get { return _code.BuiltContent; }
    }

    /// <summary>The game that shows the scene; <see cref="Reload"/> and <see cref="Restart"/> replace it, so read it each time.</summary>
    public EditorView View
    {
        get { return _view; }
    }

    public Straylight.Framework.Game Game
    {
        get { return _view.Game; }
    }

    public SceneDocument? Document
    {
        get { return _document; }
    }

    /// <summary>The entity the viewport and the inspector work on.</summary>
    public EditorSelection Selection { get; } = new EditorSelection();

    /// <summary>The scene's undo and redo steps, recorded by its edit methods and cleared when another scene opens.</summary>
    public UndoHistory History { get; } = new UndoHistory();

    public event Action? Opened;

    public event Action? SettingsChanged;

    /// <summary>Raised after an entity was added, destroyed, renamed, nested or filed, or a scene opened.</summary>
    public event Action? EntitiesChanged;

    /// <summary>Raised after each edit of the scene.</summary>
    public event Action? Edited;

    public event Action? UnsavedChanged;

    /// <summary>Raised when entities are hidden or shown in the editor's views.</summary>
    public event Action? VisibilityChanged;

    public bool IsUnsaved { get; private set; }

    /// <summary>The entities of the open scene, in the file's order; empty without one.</summary>
    public IReadOnlyList<Entity> Entities
    {
        get
        {
            if (_document is null)
            {
                return Array.Empty<Entity>();
            }

            return _document.Entities;
        }
    }

    /// <summary>The open scene file, relative to the content folder, or null.</summary>
    public string? ScenePath
    {
        get
        {
            if (_document is null)
            {
                return null;
            }

            return _document.Path;
        }
    }

    /// <summary>Opens a scene file of the project in place of the one open before; one that can't be read throws and leaves it.</summary>
    public void Open(string path)
    {
        string file = Project.GetSourcePath(path);
        string text = File.ReadAllText(file);
        SceneDocument document = SceneDocument.Parse(path, text);
        Selection.Select(null);
        _document = document;
        _hidden.Clear();
        _reload = true;
        History.Clear();
        SetUnsaved(false);
        Opened?.Invoke();
        EntitiesChanged?.Invoke();
    }

    /// <summary>Gives the game the scene as edited when it changed since it was last shown; the viewport calls it before each frame.</summary>
    public void ShowChanges()
    {
        if (!_reload || _view.IsPlaying)
        {
            return;
        }

        if (_alonePath is not null)
        {
            _reload = false;
            _view.Show(_alonePath, _aloneText);
            if (_hour >= 0)
            {
                _view.SetHour(_hour);
            }

            return;
        }

        if (_document is null)
        {
            return;
        }

        _reload = false;
        string text = _document.ToText(_hidden);
        if (_environment is not null)
        {
            text = ReplaceEnvironment(text, _environment);
        }

        _view.Show(_document.Path, text);
        if (_hour >= 0)
        {
            _view.SetHour(_hour);
        }
    }

    /// <summary>
    /// The environment the picture's day is drawn from in place of the one the scene names, as while the Day dock edits another;
    /// null for the scene's own. The file is never changed.
    /// </summary>
    public string? EnvironmentOverride
    {
        get { return _environment; }
        set
        {
            if (string.Equals(_environment, value, StringComparison.Ordinal))
            {
                return;
            }

            _environment = value;
            _reload = true;
        }
    }

    /// <summary>The environment the open scene's day is drawn from, or null when it names none.</summary>
    public string? FindEnvironment()
    {
        IReadOnlyList<Entity> entities = Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            if (!HasComponent(entities[index], SceneEnvironmentKey))
            {
                continue;
            }

            string path = ReadText(entities[index], SceneEnvironmentKey, EnvironmentKey, string.Empty);
            if (path.Length > 0)
            {
                return path;
            }
        }

        return null;
    }

    /// <summary>Shows the day at the hour, held there until another is set; it stays through a reload or a restart.</summary>
    public void SetHour(float hour)
    {
        _hour = hour;
        _view.SetHour(hour);
    }

    /// <summary>Whether the game shows a scene of the editor's own in place of the level, as while a character is made alone.</summary>
    public bool IsAlone
    {
        get { return _alonePath is not null; }
    }

    /// <summary>
    /// Shows the scene text in place of the level, which stays open and edited as it was, until <see cref="EndAlone"/>; showing
    /// the same text again loads nothing.
    /// </summary>
    public void ShowAlone(string path, string text)
    {
        if (string.Equals(_alonePath, path, StringComparison.Ordinal) && string.Equals(_aloneText, text, StringComparison.Ordinal))
        {
            return;
        }

        _alonePath = path;
        _aloneText = text;
        _reload = true;
    }

    /// <summary>Shows the level again after <see cref="ShowAlone"/>.</summary>
    public void EndAlone()
    {
        if (_alonePath is null)
        {
            return;
        }

        _alonePath = null;
        _aloneText = string.Empty;
        _reload = true;
    }

    /// <summary>Gives the game a content file as edited, such as an environment the Day dock edits; it stays through a restart.</summary>
    public void ShowFile(string path, string text)
    {
        _shownFiles[path] = text;
        _view.ShowFile(path, text);
    }

    /// <summary>Gives the game a file of the editor's own as bytes, such as a clip built in the editor; it stays through a restart.</summary>
    public void ShowFile(string path, byte[] contents)
    {
        _shownBytes[path] = contents;
        _view.ShowFile(path, contents);
    }

    /// <summary>Loads the scene into the game again at the next frame, as when a file it reads went back to what the disk has.</summary>
    public void ShowAgain()
    {
        _reload = true;
    }

    private static string ReplaceEnvironment(string text, string environment)
    {
        JsonObject? file = JsonNode.Parse(text) as JsonObject;
        JsonArray? entries = null;
        if (file is not null)
        {
            entries = file[SceneDocument.EntitiesKey] as JsonArray;
        }

        if (entries is null)
        {
            return text;
        }

        for (int index = 0; index < entries.Count; index++)
        {
            JsonObject? entry = entries[index] as JsonObject;
            JsonObject? day = null;
            if (entry is not null)
            {
                day = entry[SceneEnvironmentKey] as JsonObject;
            }

            if (day is not null)
            {
                day[EnvironmentKey] = environment;
            }
        }

        return file!.ToJsonString();
    }

    /// <summary>Writes the scene into its file; false without an open scene.</summary>
    public bool Save()
    {
        if (_document is null)
        {
            return false;
        }

        string file = Project.GetSourcePath(_document.Path);
        _document.Save(file);
        SetUnsaved(false);
        return true;
    }

    /// <summary>The scene's text as it would be saved now, or null without one.</summary>
    public string? Capture()
    {
        if (_document is null)
        {
            return null;
        }

        return _document.ToText();
    }

    /// <summary>Replaces the game with one made by a new setup, such as after the game's code was built again; edits, the View tab's mood and the view's switches stay.</summary>
    public void Reload(GameCode code)
    {
        GameSetup setup = code.CreateSetup();
        EditorView next = new EditorView(setup, code.BuiltContent, _view.Width, _view.Height, _log);
        EditorView old = _view;
        next.MoodPath = old.MoodPath;
        for (int index = 0; index < (int)ViewSwitchType.Count; index++)
        {
            ViewSwitchType type = (ViewSwitchType)index;
            bool on = old.GetSwitch(type);
            next.SetSwitch(type, on);
        }

        _view = next;
        _code = code;
        old.Dispose();
        foreach (KeyValuePair<string, string> shown in _shownFiles)
        {
            next.ShowFile(shown.Key, shown.Value);
        }

        foreach (KeyValuePair<string, byte[]> shown in _shownBytes)
        {
            next.ShowFile(shown.Key, shown.Value);
        }

        _reload = true;
        SettingsChanged?.Invoke();
    }

    /// <summary>Makes the game anew from the same code, as Stop does after Play.</summary>
    public void Restart()
    {
        Reload(_code);
    }

    public void Dispose()
    {
        History.Changed -= HandleHistoryChanged;
        _view.Dispose();
    }

    /// <summary>The first entity of the open scene with the name, or null.</summary>
    public Entity? Find(string name)
    {
        IReadOnlyList<Entity> entities = Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            if (string.Equals(entities[index].Name, name, StringComparison.Ordinal))
            {
                return entities[index];
            }
        }

        return null;
    }

    public Entity? FindById(string id)
    {
        if (_document is null || id.Length == 0)
        {
            return null;
        }

        return _document.Find(id);
    }

    /// <summary>The scene's entity that one of the game is; null for one that a template or the game itself made.</summary>
    public Entity? FindPlaced(Straylight.Framework.Entities.Entity shown)
    {
        EntityId id = Game.Names.GetId(shown);
        return id.IsNone ? null : FindById(id.ToString());
    }

    /// <summary>The entity of the game that shows one of the scene's; none while the game doesn't show it.</summary>
    public Straylight.Framework.Entities.Entity FindShown(Entity placed)
    {
        EntityId id;
        return EntityId.TryParse(placed.Id, out id) ? Game.Names.Find(id) : Straylight.Framework.Entities.Entity.None;
    }

    /// <summary>The nearest of the scene's entities that one of the game is or hangs under, looking no higher than the last; null for none.</summary>
    public Entity? FindPlacedAbove(Straylight.Framework.Entities.Entity shown, Straylight.Framework.Entities.Entity last)
    {
        Straylight.Framework.Entities.Entity above = shown;
        while (!above.IsNone)
        {
            Entity? placed = FindPlaced(above);
            if (placed is not null || above == last)
            {
                return placed;
            }

            above = Game.Transforms.GetParent(above);
        }

        return null;
    }

    /// <summary>The entity's name, or its id when it has none; false for an entity no longer in the scene.</summary>
    public bool TryGetName(Entity entity, out string name)
    {
        name = entity.Name;
        return IsAlive(entity);
    }

    public bool IsAlive(Entity entity)
    {
        return _document is not null && _document.IndexOf(entity) >= 0;
    }

    /// <summary>Adds an entity entry to the open scene, with an id no other entity has; throws without an open scene.</summary>
    public Entity AddEntity(JsonObject entry)
    {
        return AddEntity(entry, false);
    }

    /// <summary>
    /// Adds an entity entry, and with <paramref name="isLive"/> the game shows it at once, and lets go of it at once when it is undone,
    /// without loading the scene: for what nothing else in the scene is made after, such as a decal.
    /// </summary>
    public Entity AddEntity(JsonObject entry, bool isLive)
    {
        SceneDocument document = RequireDocument();
        Entity entity = new Entity(entry);
        entry[SceneEntity.IdKey] = document.MakeId(1);
        EntitiesStep step = new EntitiesStep("Add " + entity.Name, this, entity, document.Entities.Count, true, isLive);
        step.Redo();
        History.Record(step);
        return entity;
    }

    /// <summary>A name no other entity of the scene has: the given one, or it with the next free number.</summary>
    public string MakeName(string name)
    {
        HashSet<string> taken = GetNames();
        if (!taken.Contains(name))
        {
            return name;
        }

        return GetFreeName(name, taken);
    }

    /// <summary>
    /// Adds a copy of the entity and of everything nested under it, each with every component it has and a new id, named after it
    /// with the next free number; references inside the copies to entities copied with them point to the copies. Returns the top copy.
    /// </summary>
    public Entity? DuplicateEntity(Entity entity)
    {
        SceneDocument document = RequireDocument();
        if (!IsAlive(entity))
        {
            return null;
        }

        List<Entity> tree = new List<Entity>();
        tree.Add(entity);
        tree.AddRange(GetDescendants(entity));
        HashSet<string> names = GetNames();
        Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int index = 0; index < tree.Count; index++)
        {
            string id = document.MakeId(index + 1);
            ids[tree[index].Id] = id;
        }

        History.BeginGroup("Duplicate " + entity.Name);
        Entity? top = null;
        int place = document.IndexOf(GetLastOfTree(tree)) + 1;
        for (int index = 0; index < tree.Count; index++)
        {
            JsonObject copy = (JsonObject)tree[index].Entry.DeepClone();
            RewriteIds(copy, ids);
            string free = GetFreeName(tree[index].Name, names);
            names.Add(free);
            copy[SceneEntity.NameKey] = free;
            Entity added = new Entity(copy);
            EntitiesStep step = new EntitiesStep("Add " + free, this, added, place + index, true, false);
            step.Redo();
            History.Record(step);
            if (top is null)
            {
                top = added;
            }
        }

        History.EndGroup();
        return top;
    }

    /// <summary>Takes the entity and everything nested under it out of the scene.</summary>
    public void DestroyEntity(Entity entity)
    {
        if (_document is null || !IsAlive(entity))
        {
            return;
        }

        List<Entity> tree = new List<Entity>();
        tree.Add(entity);
        tree.AddRange(GetDescendants(entity));
        History.BeginGroup("Delete " + entity.Name);
        for (int index = tree.Count - 1; index >= 0; index--)
        {
            Entity doomed = tree[index];
            int place = _document.IndexOf(doomed);
            EntitiesStep step = new EntitiesStep("Delete " + doomed.Name, this, doomed, place, false, false);
            step.Redo();
            History.Record(step);
        }

        History.EndGroup();
    }

    /// <summary>Renames the entity; false for an empty name. Entities are linked by ids, so names may repeat.</summary>
    public bool RenameEntity(Entity entity, string name)
    {
        string wanted = name.Trim();
        if (!IsAlive(entity) || wanted.Length == 0)
        {
            return false;
        }

        if (string.Equals(entity.Name, wanted, StringComparison.Ordinal))
        {
            return true;
        }

        JsonObject before = (JsonObject)entity.Entry.DeepClone();
        entity.Entry[SceneEntity.NameKey] = wanted;
        RecordEntry("Rename " + before[SceneEntity.NameKey] + " to " + wanted, entity, before, true);
        return true;
    }

    /// <summary>The outline folder the entity is filed under, such as <c>Lights/Hall</c>, or null at the top.</summary>
    public string? GetFolder(Entity entity)
    {
        string folder = ReadText(entity.Entry, FolderKey);
        if (folder.Length == 0)
        {
            return null;
        }

        return folder;
    }

    /// <summary>Files the entity under an outline folder, or at the top for null or empty; kept in the file as an editor-only key.</summary>
    public void SetFolder(Entity entity, string? path)
    {
        if (!IsAlive(entity))
        {
            return;
        }

        string current = ReadText(entity.Entry, FolderKey);
        string wanted = path ?? string.Empty;
        if (string.Equals(current, wanted, StringComparison.Ordinal))
        {
            return;
        }

        JsonObject before = (JsonObject)entity.Entry.DeepClone();
        if (wanted.Length == 0)
        {
            entity.Entry.Remove(FolderKey);
        }
        else
        {
            entity.Entry[FolderKey] = wanted;
        }

        RecordEntry("Move " + entity.Name + " to folder", entity, before, true);
    }

    /// <summary>The entity template the entity starts from, or null.</summary>
    public string? GetTemplate(Entity entity)
    {
        string template = ReadText(entity.Entry, TemplateKey);
        if (template.Length == 0)
        {
            return null;
        }

        return template;
    }

    /// <summary>Makes the entity start from the entity template, or from none for null, as one undo step.</summary>
    public void SetTemplate(Entity entity, string? template)
    {
        if (!IsAlive(entity))
        {
            return;
        }

        string current = ReadText(entity.Entry, TemplateKey);
        string wanted = template ?? string.Empty;
        if (string.Equals(current, wanted, StringComparison.Ordinal))
        {
            return;
        }

        JsonObject before = (JsonObject)entity.Entry.DeepClone();
        if (wanted.Length == 0)
        {
            entity.Entry.Remove(TemplateKey);
        }
        else
        {
            entity.Entry[TemplateKey] = wanted;
        }

        RecordEntry("Start " + entity.Name + " from " + (template ?? "no template"), entity, before, true);
    }

    /// <summary>
    /// Writes the entity and what is nested under it, but its own place, as a new entity template at <paramref name="path"/> in the
    /// content folder, and makes the entity start from it; false when a file is there already.
    /// </summary>
    public bool SaveAsTemplate(Entity entity, string path)
    {
        string fullPath = Project.GetSourcePath(path);
        if (!IsAlive(entity) || File.Exists(fullPath))
        {
            return false;
        }

        List<Entity> tree = new List<Entity>();
        tree.Add(entity);
        tree.AddRange(GetDescendants(entity));
        Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int index = 0; index < tree.Count; index++)
        {
            ulong local = (ulong)(index + 1);
            ids[tree[index].Id] = local.ToString("x16", CultureInfo.InvariantCulture);
        }

        JsonArray entries = new JsonArray();
        for (int index = 0; index < tree.Count; index++)
        {
            JsonObject copy = (JsonObject)tree[index].Entry.DeepClone();
            RewriteIds(copy, ids);
            copy.Remove(FolderKey);
            if (index == 0)
            {
                copy.Remove(SceneEntity.ParentKey);
                copy.Remove(TransformName);
                copy.Remove(TemplateKey);
            }

            entries.Add(copy);
        }

        JsonObject root = new JsonObject();
        root[SceneDocument.EntitiesKey] = entries;
        JsonSerializerOptions options = new JsonSerializerOptions();
        options.WriteIndented = true;
        string text = root.ToJsonString(options);
        string? folder = Path.GetDirectoryName(fullPath);
        if (folder is not null)
        {
            Directory.CreateDirectory(folder);
        }

        SafeFile.WriteText(fullPath, text + "\n");
        SetTemplate(entity, path);
        return true;
    }

    /// <summary>
    /// Nests the entity under <paramref name="parent"/>, or takes it off its parent for null, keeping where it stands in the world; false
    /// when the parent is the entity itself or one of its descendants.
    /// </summary>
    public bool SetParent(Entity entity, Entity? parent)
    {
        if (!IsAlive(entity))
        {
            return false;
        }

        string wanted = string.Empty;
        if (parent is not null)
        {
            if (ReferenceEquals(parent, entity) || IsDescendant(parent, entity))
            {
                return false;
            }

            wanted = parent.Id;
        }

        if (string.Equals(entity.ParentId, wanted, StringComparison.Ordinal))
        {
            return true;
        }

        JsonObject before = (JsonObject)entity.Entry.DeepClone();
        Transform world = GetWorldTransform(entity);
        if (wanted.Length == 0)
        {
            entity.Entry.Remove(SceneEntity.ParentKey);
        }
        else
        {
            entity.Entry[SceneEntity.ParentKey] = wanted;
        }

        Transform parentWorld = Transform.Identity;
        if (parent is not null)
        {
            parentWorld = GetWorldTransform(parent);
        }

        Transform local = SceneTransforms.ToLocal(in world, in parentWorld);
        if (entity.Entry[TransformName] is not null || parent is not null)
        {
            SceneTransforms.Write(entity.Entry, in local);
        }

        string verb = "Nest " + entity.Name + " under " + (parent is null ? "nothing" : parent.Name);
        if (parent is null)
        {
            verb = "Take " + entity.Name + " off its parent";
        }

        RecordEntry(verb, entity, before, true);
        return true;
    }

    /// <summary>Nests every entity under <paramref name="parent"/>, or takes them off their parents for null, as one undo step.</summary>
    public void SetParent(IEnumerable<Entity> entities, Entity? parent)
    {
        List<Entity> list = new List<Entity>(entities);
        string name = "Take off parent";
        if (parent is not null)
        {
            name = "Nest under " + parent.Name;
        }

        History.BeginGroup(name);
        for (int index = 0; index < list.Count; index++)
        {
            SetParent(list[index], parent);
        }

        History.EndGroup();
    }

    /// <summary>The entity this one is nested under, or null at the top or when its parent is gone.</summary>
    public Entity? GetParent(Entity entity)
    {
        string parent = entity.ParentId;
        if (_document is null || parent.Length == 0)
        {
            return null;
        }

        Entity? found = _document.Find(parent);
        if (ReferenceEquals(found, entity))
        {
            return null;
        }

        return found;
    }

    /// <summary>The entities nested directly under this one, in the file's order.</summary>
    public IReadOnlyList<Entity> GetChildren(Entity entity)
    {
        List<Entity> children = new List<Entity>();
        IReadOnlyList<Entity> entities = Entities;
        string id = entity.Id;
        if (id.Length == 0)
        {
            return children;
        }

        for (int index = 0; index < entities.Count; index++)
        {
            Entity candidate = entities[index];
            if (!ReferenceEquals(candidate, entity) && string.Equals(candidate.ParentId, id, StringComparison.Ordinal))
            {
                children.Add(candidate);
            }
        }

        return children;
    }

    /// <summary>Every entity nested under this one, at any depth, parents before their children.</summary>
    public IReadOnlyList<Entity> GetDescendants(Entity entity)
    {
        List<Entity> descendants = new List<Entity>();
        HashSet<Entity> seen = new HashSet<Entity>();
        seen.Add(entity);
        Queue<Entity> waiting = new Queue<Entity>();
        waiting.Enqueue(entity);
        while (waiting.Count > 0)
        {
            Entity current = waiting.Dequeue();
            IReadOnlyList<Entity> children = GetChildren(current);
            for (int index = 0; index < children.Count; index++)
            {
                if (seen.Add(children[index]))
                {
                    descendants.Add(children[index]);
                    waiting.Enqueue(children[index]);
                }
            }
        }

        return descendants;
    }

    public bool IsHidden(Entity entity)
    {
        return _hidden.Contains(entity);
    }

    /// <summary>Hides the entities and everything nested under them in the editor's views, or shows them; neither saved nor undone.</summary>
    public void SetHidden(IEnumerable<Entity> entities, bool hidden)
    {
        List<Entity> list = new List<Entity>(entities);
        for (int index = 0; index < list.Count; index++)
        {
            Entity entity = list[index];
            List<Entity> tree = new List<Entity>();
            tree.Add(entity);
            tree.AddRange(GetDescendants(entity));
            for (int member = 0; member < tree.Count; member++)
            {
                if (hidden)
                {
                    _hidden.Add(tree[member]);
                }
                else
                {
                    _hidden.Remove(tree[member]);
                }
            }
        }

        _reload = true;
        VisibilityChanged?.Invoke();
    }

    public void ShowAll()
    {
        _hidden.Clear();
        _reload = true;
        VisibilityChanged?.Invoke();
    }

    /// <summary>The names of the entity's components, as they stand in its entry.</summary>
    public IReadOnlyList<string> GetComponents(Entity entity)
    {
        return entity.GetComponents();
    }

    public bool HasComponent(Entity entity, string kind)
    {
        return entity.Entry[kind] is not null;
    }

    /// <summary>The component's JSON in the entity's entry, or null; change it only through <see cref="SetComponent"/>.</summary>
    public JsonNode? GetComponent(Entity entity, string kind)
    {
        return entity.Entry[kind];
    }

    /// <summary>
    /// The component as the game's kind writes it, every value the file leaves out at its default, for the inspector's fields; null
    /// when the game doesn't know the kind or doesn't show the entity.
    /// </summary>
    public JsonObject? GetWrittenComponent(Entity entity, string kind)
    {
        ShowChanges();
        return _view.WriteRow(entity.Id, kind);
    }

    /// <summary>
    /// The component as the inspector shows it: every field the game's kind takes, at its default
    /// (<see cref="Straylight.Framework.Entities.ComponentKind.SetDefaults"/>), with the row as the kind writes it over them.
    /// </summary>
    public JsonObject? GetShownComponent(Entity entity, string kind)
    {
        JsonObject? written = GetWrittenComponent(entity, kind);
        Straylight.Framework.Entities.ComponentKind? found = _view.Game.Components.Find(kind);
        string defaults;
        if (found is null || !found.TryGetDefaults(out defaults))
        {
            return written;
        }

        JsonObject? shown = JsonNode.Parse(defaults) as JsonObject;
        if (shown is null)
        {
            return written;
        }

        if (written is not null)
        {
            List<string> keys = new List<string>();
            foreach (KeyValuePair<string, JsonNode?> property in written)
            {
                keys.Add(property.Key);
            }

            foreach (string key in keys)
            {
                JsonNode? value = written[key];
                JsonNode? copy = null;
                if (value is not null)
                {
                    copy = value.DeepClone();
                }

                shown[key] = copy;
            }
        }

        return shown;
    }

    /// <summary>A number of a component: the file's, else the game's default, else <paramref name="fallback"/>.</summary>
    public float ReadNumber(Entity entity, string kind, string key, float fallback)
    {
        JsonObject? held = entity.Entry[kind] as JsonObject;
        double number;
        if (TryReadValue(held, key, out number))
        {
            return (float)number;
        }

        JsonObject? written = _view.WriteRow(entity.Id, kind);
        if (TryReadValue(written, key, out number))
        {
            return (float)number;
        }

        return fallback;
    }

    /// <summary>A text of a component: the file's, else the game's default, else <paramref name="fallback"/>.</summary>
    public string ReadText(Entity entity, string kind, string key, string fallback)
    {
        JsonObject? held = entity.Entry[kind] as JsonObject;
        string? text;
        if (TryReadValue(held, key, out text) && text is not null)
        {
            return text;
        }

        JsonObject? written = _view.WriteRow(entity.Id, kind);
        if (TryReadValue(written, key, out text) && text is not null)
        {
            return text;
        }

        return fallback;
    }

    private static bool TryReadValue<T>(JsonObject? component, string key, out T? value)
    {
        value = default;
        if (component is null)
        {
            return false;
        }

        JsonValue? held = component[key] as JsonValue;
        return held is not null && held.TryGetValue(out value);
    }

    /// <summary>The names of the components the game knows, which an entity may be given.</summary>
    public List<string> GetKnownComponents()
    {
        List<string> names = new List<string>();
        ReadOnlySpan<ComponentKind> kinds = Game.Components.All;
        for (int index = 0; index < kinds.Length; index++)
        {
            names.Add(kinds[index].Name);
        }

        names.Sort(StringComparer.Ordinal);
        return names;
    }

    /// <summary>The module a component comes from, by the namespace of the kind that reads it, for the inspector's rail.</summary>
    public string GetCategory(string kind)
    {
        ComponentKind? found = Game.Components.Find(kind);
        if (found is null)
        {
            return "Other";
        }

        System.Type type = found.GetType();
        return Inspector.ComponentChoices.GetModule(type.Namespace);
    }

    /// <summary>Gives the entity the component as the JSON describes it, replacing the one it has, or removes it for null.</summary>
    public void SetComponent(Entity entity, string kind, JsonNode? value)
    {
        if (!IsAlive(entity))
        {
            return;
        }

        JsonObject before = (JsonObject)entity.Entry.DeepClone();
        if (value is null)
        {
            entity.Entry.Remove(kind);
        }
        else
        {
            entity.Entry[kind] = value.DeepClone();
        }

        bool moved = string.Equals(kind, TransformName, StringComparison.Ordinal) && value is not null;
        bool live = Tools.IsLive(kind) && value is not null;
        bool shown = false;
        if (moved)
        {
            // A move shows at once, and the scene is loaded again once it is recorded, so bodies follow.
            _view.ShowLive(entity);
        }
        else if (live && !_reload)
        {
            shown = _view.ShowLiveRow(entity, kind);
        }

        RecordEntry("Edit " + entity.Name, entity, before, false, shown);
        if (!shown && !moved)
        {
            _reload = true;
        }
    }

    /// <summary>Gives the entity the component with its defaults (an empty object), unless it has it already.</summary>
    public void AddComponent(Entity entity, string kind)
    {
        if (!IsAlive(entity) || entity.Entry[kind] is not null)
        {
            return;
        }

        JsonObject before = (JsonObject)entity.Entry.DeepClone();
        entity.Entry[kind] = CreateComponent(kind);
        string? companion = EntityPreset.GetCompanion(kind);
        if (companion is not null && entity.Entry[companion] is null)
        {
            entity.Entry[companion] = new JsonObject();
        }

        RecordEntry("Add " + kind + " to " + entity.Name, entity, before, false);
        _reload = true;
    }

    /// <summary>A new component: what the game's kind starts it with, else the editor's preset for it, else an empty object.</summary>
    private JsonNode CreateComponent(string kind)
    {
        Straylight.Framework.Entities.ComponentKind? found = _view.Game.Components.Find(kind);
        string start;
        if (found is not null && found.TryGetStart(out start))
        {
            JsonNode? parsed = JsonNode.Parse(start);
            if (parsed is not null)
            {
                return parsed;
            }
        }

        return EntityPreset.CreateComponent(kind);
    }

    public void RemoveComponent(Entity entity, string kind)
    {
        if (!IsAlive(entity) || entity.Entry[kind] is null)
        {
            return;
        }

        JsonObject before = (JsonObject)entity.Entry.DeepClone();
        entity.Entry.Remove(kind);
        RecordEntry("Remove " + kind + " from " + entity.Name, entity, before, false);
        _reload = true;
    }

    /// <summary>The entity's place under its parent, as its entry has it.</summary>
    public Transform GetLocalTransform(Entity entity)
    {
        return SceneTransforms.Read(entity.Entry);
    }

    /// <summary>Sets the entity's place under its parent; a drag records it in the history's open group, and the game moves it at once.</summary>
    public void SetLocalTransform(Entity entity, in Transform local)
    {
        if (!IsAlive(entity))
        {
            return;
        }

        JsonObject before = (JsonObject)entity.Entry.DeepClone();
        SceneTransforms.Write(entity.Entry, in local);
        RecordEntry("Move " + entity.Name, entity, before, false);
        _view.ShowLive(entity);
    }

    /// <summary>The entity's place in the world: its entry's place under the places of its parents.</summary>
    public Transform GetWorldTransform(Entity entity)
    {
        Transform world = GetLocalTransform(entity);
        Entity? parent = GetParent(entity);
        int guard = 0;
        while (parent is not null && guard < 4096)
        {
            Transform parentLocal = GetLocalTransform(parent);
            world = SceneTransforms.Combine(in world, in parentLocal);
            parent = GetParent(parent);
            guard++;
        }

        return world;
    }

    /// <summary>Sets the entity's place in the world, written as its place under its parent.</summary>
    public void SetWorldTransform(Entity entity, in Transform world)
    {
        Transform parentWorld = Transform.Identity;
        Entity? parent = GetParent(entity);
        if (parent is not null)
        {
            parentWorld = GetWorldTransform(parent);
        }

        Transform local = SceneTransforms.ToLocal(in world, in parentWorld);
        SetLocalTransform(entity, in local);
    }

    /// <summary>Puts an entity back as an undo step had it, recording nothing.</summary>
    internal void ApplyEntry(Entity entity, JsonObject snapshot)
    {
        JsonObject entry = entity.Entry;
        entry.Clear();
        foreach (KeyValuePair<string, JsonNode?> property in snapshot)
        {
            JsonNode? value = null;
            if (property.Value is not null)
            {
                value = property.Value.DeepClone();
            }

            entry[property.Key] = value;
        }

        _document?.MarkChanged();
        _reload = true;
        EntitiesChanged?.Invoke();
        MarkEdited();
    }

    /// <summary>Puts an entity into the scene at a place in its order, recording nothing; true when the game shows it already, as a live one.</summary>
    internal bool AddAt(int index, Entity entity, bool isLive)
    {
        SceneDocument document = RequireDocument();
        document.Insert(index, entity);
        bool isShown = isLive && ShowsScene && _view.ShowAdded(entity);
        MarkEntities(isShown);
        return isShown;
    }

    /// <summary>Takes one entity's entry out of the scene, recording nothing; true when it is gone from the game already, as a live one.</summary>
    internal bool RemoveEntry(Entity entity, bool isLive)
    {
        if (_document is null)
        {
            return false;
        }

        Selection.Deselect(entity);
        _hidden.Remove(entity);
        _document.Remove(entity);
        bool isShown = isLive && ShowsScene && _view.ShowRemoved(entity);
        MarkEntities(isShown);
        return isShown;
    }

    // Whether the game shows the open scene as it is now.
    private bool ShowsScene
    {
        get { return !_reload && _alonePath is null; }
    }

    private void MarkEntities(bool isShown)
    {
        if (!isShown)
        {
            _reload = true;
        }

        EntitiesChanged?.Invoke();
        MarkEdited();
    }

    private void RecordEntry(string verb, Entity entity, JsonObject before, bool entities)
    {
        RecordEntry(verb, entity, before, entities, false);
    }

    private void RecordEntry(string verb, Entity entity, JsonObject before, bool entities, bool shown)
    {
        JsonObject after = (JsonObject)entity.Entry.DeepClone();
        EntryStep step = new EntryStep(verb, this, entity, before, after, shown);
        History.Record(step);
        _document?.MarkChanged();
        if (entities)
        {
            _reload = true;
            EntitiesChanged?.Invoke();
        }

        MarkEdited();
    }

    // A step recorded after the game showed it at once (a drag, a live row) needs no reload; every other change does.
    private void HandleHistoryChanged()
    {
        if (History.RecordedShown)
        {
            return;
        }

        _reload = true;
    }

    private SceneDocument RequireDocument()
    {
        if (_document is null)
        {
            throw new InvalidOperationException("Open a scene before adding entities.");
        }

        return _document;
    }

    private bool IsDescendant(Entity candidate, Entity ancestor)
    {
        IReadOnlyList<Entity> descendants = GetDescendants(ancestor);
        for (int index = 0; index < descendants.Count; index++)
        {
            if (ReferenceEquals(descendants[index], candidate))
            {
                return true;
            }
        }

        return false;
    }

    private Entity GetLastOfTree(List<Entity> tree)
    {
        Entity last = tree[0];
        int lastIndex = _document!.IndexOf(last);
        for (int index = 1; index < tree.Count; index++)
        {
            int place = _document.IndexOf(tree[index]);
            if (place > lastIndex)
            {
                lastIndex = place;
                last = tree[index];
            }
        }

        return last;
    }

    private HashSet<string> GetNames()
    {
        HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<Entity> entities = Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            names.Add(entities[index].Name);
        }

        return names;
    }

    /// <summary>Rewrites every text in the entry that is one of the ids to its new id: its own, its parent's and its references.</summary>
    private static void RewriteIds(JsonNode node, Dictionary<string, string> ids)
    {
        JsonObject? obj = node as JsonObject;
        if (obj is not null)
        {
            List<string> keys = new List<string>();
            foreach (KeyValuePair<string, JsonNode?> property in obj)
            {
                keys.Add(property.Key);
            }

            for (int index = 0; index < keys.Count; index++)
            {
                JsonNode? child = obj[keys[index]];
                string? replaced = Replace(child, ids);
                if (replaced is not null)
                {
                    obj[keys[index]] = replaced;
                }
                else if (child is not null)
                {
                    RewriteIds(child, ids);
                }
            }

            return;
        }

        JsonArray? array = node as JsonArray;
        if (array is null)
        {
            return;
        }

        for (int index = 0; index < array.Count; index++)
        {
            JsonNode? child = array[index];
            string? replaced = Replace(child, ids);
            if (replaced is not null)
            {
                array[index] = replaced;
            }
            else if (child is not null)
            {
                RewriteIds(child, ids);
            }
        }
    }

    private static string? Replace(JsonNode? node, Dictionary<string, string> ids)
    {
        JsonValue? value = node as JsonValue;
        string? text;
        if (value is null || !value.TryGetValue(out text) || text is null)
        {
            return null;
        }

        string? replaced;
        if (ids.TryGetValue(text, out replaced))
        {
            return replaced;
        }

        return null;
    }

    private static string ReadText(JsonObject entry, string key)
    {
        JsonValue? value = entry[key] as JsonValue;
        string? text;
        if (value is null || !value.TryGetValue(out text) || text is null)
        {
            return string.Empty;
        }

        return text;
    }

    /// <summary>The name without a trailing number, numbered from 2 up until none of <paramref name="taken"/> is it.</summary>
    private static string GetFreeName(string name, HashSet<string> taken)
    {
        string baseName = name;
        int space = name.LastIndexOf(' ');
        int ignored;
        if (space > 0 && int.TryParse(name.AsSpan(space + 1), NumberStyles.None, CultureInfo.InvariantCulture, out ignored))
        {
            baseName = name.Substring(0, space);
        }

        int number = 2;
        string free = baseName + " " + number.ToString(CultureInfo.InvariantCulture);
        while (taken.Contains(free))
        {
            number++;
            free = baseName + " " + number.ToString(CultureInfo.InvariantCulture);
        }

        return free;
    }

    private void MarkEdited()
    {
        Edited?.Invoke();
        SetUnsaved(true);
    }

    private void SetUnsaved(bool unsaved)
    {
        if (IsUnsaved == unsaved)
        {
            return;
        }

        IsUnsaved = unsaved;
        UnsavedChanged?.Invoke();
    }
}
