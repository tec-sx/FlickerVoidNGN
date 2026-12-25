using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Threads;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Scenes;

/// <summary>
/// Loads, unloads and writes scenes, spawns templates and travels from scene to scene. Loading makes a scene's entities in one
/// batch and hands each kind all its rows at once, in the kinds' order. Structure changes the frame asked for (a travel) are done in
/// <see cref="Update"/> at the frame's end, which also lists what happened for the next frame. Pattern: Facade.
/// </summary>
public sealed class SceneManager
{
    /// <summary>Spawned copies' ids are this combined with a count, so they never meet an authored id.</summary>
    private static readonly EntityId SpawnSeed = new EntityId(0x5370_6177_6e65_6400);

    private readonly EntityManager _entities;
    private readonly EntityNames _names;
    private readonly TransformManager _transforms;
    private readonly ComponentKinds _kinds;
    private readonly TagTable _entityTags;
    private readonly RuleChanges _ruleChanges;
    private readonly ResourceManager _resources;
    private readonly ThreadManager _threads;
    private readonly LogCategory _log;
    private readonly SceneBuild _build;
    private readonly SceneContext _context;
    private readonly SceneReadJob _reading;
    private readonly List<Entity> _travellers = new List<Entity>();
    private Scene[] _loaded = new Scene[4];
    private int _loadedCount;
    private Scene[] _apart = new Scene[2];
    private int _apartCount;
    private SceneEvent[] _events = new SceneEvent[8];
    private int _eventCount;
    private SceneEvent[] _pending = new SceneEvent[8];
    private int _pendingCount;
    private Entity[] _scratch = new Entity[64];
    private string? _travelPath;
    private Tag _travelArrival;
    private ulong _spawnCount;
    private bool _playing;

    public SceneManager(
        EntityManager entities,
        EntityNames names,
        TransformManager transforms,
        ComponentKinds kinds,
        TagRegistry tags,
        TagTable entityTags,
        RuleChanges ruleChanges,
        ResourceManager resources,
        ThreadManager threads,
        LogCategory log)
    {
        _entities = entities;
        _names = names;
        _transforms = transforms;
        _kinds = kinds;
        _entityTags = entityTags;
        _ruleChanges = ruleChanges;
        _resources = resources;
        _threads = threads;
        _log = log;
        _build = new SceneBuild(this);
        _context = new SceneContext(resources, tags, names, log);
        _reading = new SceneReadJob(resources);
        SceneFileLoader sceneLoader = new SceneFileLoader();
        EntityTemplateLoader templateLoader = new EntityTemplateLoader();
        resources.Register(ResourceType.Binary<SceneFile>("scene", sceneLoader, new string[] { ".slscene" }));
        resources.Register(ResourceType.Binary<EntityTemplate>("template", templateLoader, new string[] { ".slentity" }));
    }

    /// <summary>The loaded scenes, the main one first.</summary>
    public ReadOnlySpan<Scene> Loaded
    {
        get
        {
            return new ReadOnlySpan<Scene>(_loaded, 0, _loadedCount);
        }
    }

    /// <summary>The scenes loaded apart, which only their owner unloads.</summary>
    public ReadOnlySpan<Scene> Apart
    {
        get
        {
            return new ReadOnlySpan<Scene>(_apart, 0, _apartCount);
        }
    }

    /// <summary>The scene loaded first, which a travel replaces and spawned copies join; null when none is loaded.</summary>
    public Scene? Main
    {
        get
        {
            if (_loadedCount == 0)
            {
                return null;
            }

            return _loaded[0];
        }
    }

    /// <summary>What happened up to the last frame's end: loaded, unloaded, travelled.</summary>
    public ReadOnlySpan<SceneEvent> Events
    {
        get
        {
            return new ReadOnlySpan<SceneEvent>(_events, 0, _eventCount);
        }
    }

    public bool IsPlaying
    {
        get
        {
            return _playing;
        }
    }

    /// <summary>Whether a travel was asked for and has not come yet: its scene is being read, or the frame has not ended.</summary>
    public bool IsTravelling
    {
        get
        {
            return _travelPath is not null;
        }
    }

    /// <summary>Loads a scene beside those loaded; a missing or broken file, or one whose ids are loaded already, throws <see cref="ResourceException"/>.</summary>
    public Scene Load(string path)
    {
        Scene? scene;
        string problem;
        if (!TryLoad(path, false, out scene, out problem))
        {
            throw new ResourceException(path, problem, null);
        }

        return scene!;
    }

    public bool TryLoad(string path, out Scene? scene, out string problem)
    {
        return TryLoad(path, false, out scene, out problem);
    }

    /// <summary>
    /// Loads a scene apart from the game's, such as a menu's stage: it is no <see cref="Main"/> and not among the <see cref="Loaded"/>,
    /// no travel, save or new game takes it, spawned copies never join it, and only <see cref="Unload"/> takes it away. Its ids are its
    /// own (<see cref="Scene.Find"/>), and it takes no row of a kind that <see cref="ComponentKind.BelongsToWorld"/>. Its rows are
    /// activated with play like any. A missing or broken file throws <see cref="ResourceException"/>.
    /// </summary>
    public Scene LoadApart(string path)
    {
        Scene? scene;
        string problem;
        if (!TryLoad(path, true, out scene, out problem))
        {
            throw new ResourceException(path, problem, null);
        }

        return scene!;
    }

    /// <summary>
    /// Adds the entities of a scene file's text to a loaded scene as if its own file had them, without loading it again: the editor
    /// shows a new entity this way. The text must not change afterwards, as kept rows lie in it. False, with nothing added, for a broken
    /// text or an id that is loaded already.
    /// </summary>
    public bool TryAdd(Scene scene, ReadOnlyMemory<byte> text, out string problem)
    {
        SceneFile file;
        try
        {
            file = SceneFile.Read(text, scene.Path);
        }
        catch (InvalidDataException exception)
        {
            problem = exception.Message;
            return false;
        }

        if (!TryBuild(file, scene.Names, out problem))
        {
            return false;
        }

        Make(scene);
        Activate();
        return true;
    }

    /// <summary>Destroys the scene's entities, travellers too; their ids are free at once, their rows go at the frame's end. A scene apart goes too.</summary>
    public void Unload(Scene scene)
    {
        if (!scene.IsLoaded)
        {
            return;
        }

        ReadOnlySpan<Entity> entities = scene.Entities;
        for (int i = 0; i < entities.Length; i++)
        {
            _entities.Destroy(entities[i]);
        }

        if (scene.IsApart)
        {
            TakeOut(_apart, ref _apartCount, scene);
        }
        else
        {
            TakeOut(_loaded, ref _loadedCount, scene);
        }

        scene.MarkUnloaded();
        AddEvent(SceneEventType.Unloaded, scene, Tag.None);
    }

    /// <summary>
    /// Reads the scene of the path in the background, while the game goes on; at the end of the frame it is read in, every loaded scene
    /// goes and it comes. A travel asked for before that takes this one's place. Travellers and everything under them are carried
    /// over and stand where the first entity of the new scene carrying <paramref name="arrival"/> stands. One the new scene's file holds
    /// itself takes that entry's place, and stands there when no arrival is given; any other stays where it was. A scene that can't
    /// be loaded leaves the game where it is.
    /// </summary>
    public void Travel(string path, Tag arrival)
    {
        _travelPath = path;
        _travelArrival = arrival;
        ReadAhead(path);
    }

    /// <summary>A traveller is carried over by a travel, with everything under it.</summary>
    public void SetTraveller(Entity entity, bool traveller)
    {
        int at = _travellers.IndexOf(entity);
        if (traveller && at < 0)
        {
            _travellers.Add(entity);
        }
        else if (!traveller && at >= 0)
        {
            _travellers.RemoveAt(at);
        }
    }

    public bool IsTraveller(Entity entity)
    {
        return _travellers.Contains(entity);
    }

    /// <summary>The template of a path, read once and kept; a missing or broken file throws <see cref="ResourceException"/>.</summary>
    public EntityTemplate GetTemplate(string path)
    {
        return _resources.Load<EntityTemplate>(path);
    }

    /// <summary>A copy of the template, its root at the place under the parent (<see cref="Entity.None"/> at the top), in the main scene.</summary>
    public Entity Spawn(EntityTemplate template, in Transform place, Entity parent)
    {
        _build.Begin(template.Path);
        EntityId id = NextSpawnId();
        int root = _build.AddCopy(template, id, parent, EntityId.None, place, SceneOriginType.SpawnedPart);
        MakeSpawned(template);
        return _build.Entities[root];
    }

    /// <summary>Many copies at the top, one pass per kind for all of them; <paramref name="roots"/> gets each copy's root.</summary>
    public void Spawn(EntityTemplate template, ReadOnlySpan<Transform> places, Span<Entity> roots)
    {
        if (roots.Length < places.Length)
        {
            throw new ArgumentException("There is a root for every place.", nameof(roots));
        }

        _build.Begin(template.Path);
        int[] rootPlaces = new int[places.Length];
        for (int i = 0; i < places.Length; i++)
        {
            EntityId id = NextSpawnId();
            rootPlaces[i] = _build.AddCopy(template, id, Entity.None, EntityId.None, places[i], SceneOriginType.SpawnedPart);
        }

        MakeSpawned(template);
        for (int i = 0; i < places.Length; i++)
        {
            roots[i] = _build.Entities[rootPlaces[i]];
        }
    }

    /// <summary>Play began: every loaded row is activated, kind by kind, and later loads and spawns are activated as they come.</summary>
    public void Play()
    {
        if (_playing)
        {
            return;
        }

        _playing = true;
        ReadOnlySpan<ComponentKind> kinds = _kinds.All;
        for (int k = 0; k < kinds.Length; k++)
        {
            if (kinds[k].ActivatesWhileEditing)
            {
                continue;
            }

            int count = GatherLoaded(kinds[k]);
            if (count > 0)
            {
                kinds[k].Activate(new ReadOnlySpan<Entity>(_scratch, 0, count));
            }
        }
    }

    /// <summary>Play stopped: every loaded row is deactivated, the kinds in reverse order.</summary>
    public void Stop()
    {
        if (!_playing)
        {
            return;
        }

        _playing = false;
        ReadOnlySpan<ComponentKind> kinds = _kinds.All;
        for (int k = kinds.Length - 1; k >= 0; k--)
        {
            if (kinds[k].ActivatesWhileEditing)
            {
                continue;
            }

            int count = GatherLoaded(kinds[k]);
            if (count > 0)
            {
                kinds[k].Deactivate(new ReadOnlySpan<Entity>(_scratch, 0, count));
            }
        }
    }

    /// <summary>The scenes' turn at the frame's end: what happened is listed for the next frame, and a travel asked for is done.</summary>
    public void Update()
    {
        _eventCount = 0;
        Publish();
        if (_travelPath is null || !ReadAhead(_travelPath))
        {
            return;
        }

        Tag arrival = _travelArrival;
        _travelPath = null;
        _travelArrival = Tag.None;
        DoTravel(arrival);
        Publish();
    }

    /// <summary>Whether the scene to travel to is read; if it is not being read yet, that begins once the one before is done.</summary>
    private bool ReadAhead(string path)
    {
        if (!string.Equals(_reading.Path, path, StringComparison.Ordinal))
        {
            if (_reading.IsBusy)
            {
                return false;
            }

            _reading.Path = path;
            _threads.Start(_reading);
        }

        return _reading.IsDone;
    }

    /// <summary>At the frame's end, before the tables remove their rows: the scenes forget the destroyed and remember the authored ones among them.</summary>
    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int s = 0; s < _loadedCount; s++)
        {
            Forget(_loaded[s], destroyed);
        }

        for (int s = 0; s < _apartCount; s++)
        {
            Forget(_apart[s], destroyed);
            _apart[s].Names.RemoveDestroyed(destroyed);
        }

        for (int i = _travellers.Count - 1; i >= 0; i--)
        {
            if (!_entities.IsAlive(_travellers[i]))
            {
                _travellers.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Reads one row of an entity of a loaded scene again, in place of the one it has, without loading the scene: the editor shows an
    /// edit this way while it is dragged. The row is activated as a load would. False when no kind has the name or no scene has the
    /// entity.
    /// </summary>
    public bool ReadAgain(Entity entity, string kindName, JsonElement row)
    {
        ComponentKind? kind = _kinds.Find(kindName);
        Scene? scene = FindScene(entity);
        if (kind is null || scene is null || (scene.IsApart && kind.BelongsToWorld))
        {
            return false;
        }

        if (!kind.ReadsOver && kind.Has(entity))
        {
            kind.Remove(entity);
        }

        EntityId id = scene.Names.GetId(entity);
        string name = scene.Names.GetName(entity);
        Entity parent = _transforms.GetParent(entity);
        _build.Begin(scene.Path);
        _build.AddMade(entity, id, name, parent, kindName, row);
        BuildKind? rows = _build.FindKind(kindName);
        if (rows is null)
        {
            return false;
        }

        ReadRows(kind, rows, scene.Names, scene.IsApart);
        _ruleChanges.Move();
        scene.ForgetKept(id, kindName);
        if (!kind.Has(entity))
        {
            scene.Kept.Add(new KeptRow(id, kindName, row.Clone()));
        }
        else if (_playing || kind.ActivatesWhileEditing)
        {
            kind.Activate(new ReadOnlySpan<Entity>(_build.Entities, 0, 1));
        }

        return true;
    }

    // The kind's rows; one that is no object or can't share its entity with a row already read is told and left out, and so are those not read yet when reading throws: the entities
    // are made and a travel has no scene to go back to, so the scene goes on.
    private void ReadRows(ComponentKind kind, BuildKind rows, EntityNames names, bool apart)
    {
        _context.Begin(_build, rows, names, apart);
        try
        {
            int count = rows.Count;
            int row = 0;
            while (row < count && !kind.ReadsAnyValue)
            {
                if (rows.Data[row].ValueKind != JsonValueKind.Object)
                {
                    _context.Problem(row, "its " + kind.Name + " is not an object.");
                }
                else
                {
                    string? other = FindExcluded(kind, _build.Entities[rows.Places[row]]);
                    if (other is null)
                    {
                        row++;
                        continue;
                    }

                    _context.Problem(row, "its " + kind.Name + " can't share an entity with its " + other + ", so it is left out.");
                }

                count--;
                rows.Swap(row, count);
            }

            ReadOnlySpan<Entity> entities = Gather(rows, null).Slice(0, count);
            ReadOnlySpan<JsonElement> data = new ReadOnlySpan<JsonElement>(rows.Data, 0, count);
            kind.Read(entities, data, _context);
            _context.TellUnread(kind.Name, count);
        }
        catch (Exception exception)
        {
            _log.Write(LogLevel.Error, _build.Path + ": reading its " + kind.Name + " rows failed, so those not read yet were left out.", exception);
        }
        finally
        {
            _context.End();
        }
    }

    private string? FindExcluded(ComponentKind kind, Entity entity)
    {
        IReadOnlyList<string> excluded = kind.Excluded;
        for (int i = 0; i < excluded.Count; i++)
        {
            ComponentKind? other = _kinds.Find(excluded[i]);
            if (other is not null && other.Has(entity))
            {
                return other.Name;
            }
        }

        return null;
    }

    private Scene? FindScene(Entity entity)
    {
        for (int s = 0; s < _loadedCount; s++)
        {
            if (_loaded[s].Contains(entity))
            {
                return _loaded[s];
            }
        }

        for (int s = 0; s < _apartCount; s++)
        {
            if (_apart[s].Contains(entity))
            {
                return _apart[s];
            }
        }

        return null;
    }

    /// <summary>
    /// Writes the scene's file entries as they are now, for the editor: a placed copy writes only what differs from its template, and
    /// the rows of kinds nobody declared and those their kinds refused are written back as they were read. Parts, spawned copies and
    /// travellers are not written.
    /// </summary>
    public void Save(Scene scene, string path)
    {
        ArrayBufferWriter<byte> output = WriteEntries(scene, SceneOriginType.Authored);
        _resources.Write(path, output.WrittenSpan);
    }

    /// <summary>Destroys every loaded scene, as a new game does before it loads its first; scenes apart stay.</summary>
    public void UnloadAll()
    {
        while (_loadedCount > 0)
        {
            Unload(_loaded[_loadedCount - 1]);
        }
    }

    /// <summary>
    /// The scenes' part of a save. For each loaded scene: its path, the authored entities destroyed and the copies spawned since it
    /// loaded, the travellers it holds (whole, as scene entries), and each saved kind's state of its entities.
    /// </summary>
    internal void SaveState(SaveWriter writer)
    {
        writer.Write(_spawnCount);
        writer.Write(_travellers.Count);
        for (int i = 0; i < _travellers.Count; i++)
        {
            writer.Write(_names.GetId(_travellers[i]));
        }

        writer.Write(_loadedCount);
        for (int s = 0; s < _loadedCount; s++)
        {
            Scene scene = _loaded[s];
            int block = writer.BeginBlock();
            writer.Write(scene.Path);
            writer.Write(scene.Destroyed.Count);
            for (int i = 0; i < scene.Destroyed.Count; i++)
            {
                writer.Write(scene.Destroyed[i]);
            }

            writer.Write(scene.Spawned.Count);
            for (int i = 0; i < scene.Spawned.Count; i++)
            {
                SpawnRecord record = scene.Spawned[i];
                writer.Write(record.Template);
                writer.Write(record.Root);
                writer.Write(record.Parent);
                TransformKind.WritePlace(writer, record.Place);
            }

            ArrayBufferWriter<byte> carried = WriteEntries(scene, SceneOriginType.Carried);
            writer.Write(carried.WrittenSpan);
            ReadOnlySpan<ComponentKind> kinds = _kinds.All;
            int saved = 0;
            for (int k = 0; k < kinds.Length; k++)
            {
                if (kinds[k].IsSaved)
                {
                    saved++;
                }
            }

            writer.Write(saved);
            for (int k = 0; k < kinds.Length; k++)
            {
                ComponentKind kind = kinds[k];
                if (!kind.IsSaved)
                {
                    continue;
                }

                writer.Write(kind.Name);
                int rows = writer.BeginBlock();
                kind.Save(scene.Entities, _names, writer);
                writer.EndBlock(rows);
            }

            writer.EndBlock(block);
        }
    }

    /// <summary>Whether the game has every scene and template the save names; false with the first it lacks.</summary>
    internal bool CheckState(ref SaveReader reader, out string problem)
    {
        reader.ReadLong();
        int travellerCount = reader.ReadInt();
        for (int i = 0; i < travellerCount; i++)
        {
            reader.ReadId();
        }

        int sceneCount = reader.ReadInt();
        for (int s = 0; s < sceneCount; s++)
        {
            SaveReader block = reader.ReadBlock();
            string path = block.ReadText();
            SceneFile? file;
            string? fileProblem;
            if (!_resources.TryLoad(path, out file, out fileProblem))
            {
                problem = "it needs " + path + ": " + fileProblem;
                return false;
            }

            int destroyedCount = block.ReadInt();
            for (int i = 0; i < destroyedCount; i++)
            {
                block.ReadId();
            }

            int spawnedCount = block.ReadInt();
            for (int i = 0; i < spawnedCount; i++)
            {
                SpawnRecord spawned = ReadSpawned(ref block);
                EntityTemplate? template;
                if (!TryGetTemplate(spawned.Template, out template, out fileProblem))
                {
                    problem = "it needs " + spawned.Template + ": " + fileProblem;
                    return false;
                }
            }
        }

        problem = string.Empty;
        return true;
    }

    /// <summary>Every loaded scene goes, and each saved one is loaded as authored with what the save kept laid over it.</summary>
    internal void LoadState(ref SaveReader reader)
    {
        ulong spawnCount = reader.ReadLong();
        int travellerCount = reader.ReadInt();
        EntityId[] travellers = new EntityId[travellerCount];
        for (int i = 0; i < travellerCount; i++)
        {
            travellers[i] = reader.ReadId();
        }

        UnloadAll();
        _travellers.Clear();
        _travelPath = null;
        int sceneCount = reader.ReadInt();
        for (int s = 0; s < sceneCount; s++)
        {
            SaveReader block = reader.ReadBlock();
            LoadSavedScene(ref block);
        }

        _spawnCount = spawnCount;
        for (int i = 0; i < travellers.Length; i++)
        {
            Entity traveller = _names.Find(travellers[i]);
            if (!traveller.IsNone)
            {
                _travellers.Add(traveller);
            }
        }
    }

    /// <summary>A new game: no scene, no traveller, and spawned ids count from the start.</summary>
    internal void ResetState()
    {
        UnloadAll();
        _travellers.Clear();
        _travelPath = null;
        _spawnCount = 0;
    }

    internal bool TryGetTemplate(string path, out EntityTemplate? template, out string? problem)
    {
        return _resources.TryLoad(path, out template, out problem);
    }

    private void LoadSavedScene(ref SaveReader reader)
    {
        string path = reader.ReadText();
        int destroyedCount = reader.ReadInt();
        EntityId[] destroyed = new EntityId[destroyedCount];
        for (int i = 0; i < destroyedCount; i++)
        {
            destroyed[i] = reader.ReadId();
        }

        int spawnedCount = reader.ReadInt();
        SpawnRecord[] spawned = new SpawnRecord[spawnedCount];
        for (int i = 0; i < spawnedCount; i++)
        {
            spawned[i] = ReadSpawned(ref reader);
        }

        ReadOnlySpan<byte> carried = reader.ReadBytes();
        SceneFile? file;
        string? problem;
        if (!_resources.TryLoad(path, out file, out problem))
        {
            throw new InvalidDataException("A saved scene was not loaded: " + problem);
        }

        _build.Begin(path);
        _build.AddFile(file!, SceneOriginType.Authored);
        HashSet<EntityId> carriedIds = new HashSet<EntityId>();
        if (!carried.IsEmpty)
        {
            byte[] travellersText = carried.ToArray();
            SceneFile travellers = SceneFile.Read(travellersText, path);
            _build.AddFile(travellers, SceneOriginType.Carried);
            for (int i = 0; i < travellers.Count; i++)
            {
                carriedIds.Add(travellers.Ids[i]);
            }
        }

        List<SpawnRecord> kept = new List<SpawnRecord>(spawnedCount);
        for (int i = 0; i < spawnedCount; i++)
        {
            EntityTemplate? template;
            if (!TryGetTemplate(spawned[i].Template, out template, out problem))
            {
                _log.Write(LogLevel.Warning, path + ": a spawned copy was not spawned again: " + problem);
                continue;
            }

            _build.AddCopy(template!, spawned[i].Root, Entity.None, spawned[i].Parent, spawned[i].Place, SceneOriginType.SpawnedPart);
            kept.Add(spawned[i]);
        }

        _build.LeaveOut(carriedIds);
        if (!_build.Finish(_names, null, out problem) || !IdsAreFree(_names, false, out problem))
        {
            throw new InvalidDataException(path + ": the saved scene was not loaded: " + problem);
        }

        Scene scene = new Scene(path, _names, _build.Count, false);
        Make(scene);
        scene.Spawned.AddRange(kept);
        for (int i = 0; i < destroyed.Length; i++)
        {
            Entity entity = scene.Find(destroyed[i]);
            if (!entity.IsNone && !carriedIds.Contains(destroyed[i]))
            {
                _entities.Destroy(entity);
                scene.Remove(entity);
            }

            scene.Destroyed.Add(destroyed[i]);
        }

        int kindCount = reader.ReadInt();
        for (int k = 0; k < kindCount; k++)
        {
            string name = reader.ReadText();
            SaveReader rows = reader.ReadBlock();
            ComponentKind? kind = _kinds.Find(name);
            if (kind is null)
            {
                _log.Write(LogLevel.Warning, path + ": the save keeps rows of the kind '" + name + "', which no part declared; they were skipped.");
                continue;
            }

            kind.Load(scene.Entities, _names, ref rows);
        }

        AddLoaded(scene);
        ActivateScene(scene);

        AddEvent(SceneEventType.Loaded, scene, Tag.None);
        LetGo(file!);
    }

    private static SpawnRecord ReadSpawned(ref SaveReader reader)
    {
        SpawnRecord record = new SpawnRecord();
        record.Template = reader.ReadText();
        record.Root = reader.ReadId();
        record.Parent = reader.ReadId();
        record.Place = TransformKind.ReadPlace(ref reader);
        return record;
    }

    // The entries of the scene's entities that came in one way, as a scene file writes them.
    private ArrayBufferWriter<byte> WriteEntries(Scene scene, SceneOriginType origin)
    {
        SceneFile? file;
        string? problem;
        string? schema = null;
        if (origin == SceneOriginType.Authored && _resources.TryLoad(scene.Path, out file, out problem))
        {
            schema = file!.Schema;
        }

        ArrayBufferWriter<byte> output = new ArrayBufferWriter<byte>();
        ArrayBufferWriter<byte> row = new ArrayBufferWriter<byte>();
        bool first = true;
        Utf8JsonWriter entry = new Utf8JsonWriter(output);
        Utf8JsonWriter rowWriter = new Utf8JsonWriter(row);
        try
        {
            ReadOnlySpan<Entity> entities = scene.Entities;
            for (int i = 0; i < entities.Length; i++)
            {
                if (scene.GetOrigin(i) != origin)
                {
                    continue;
                }

                if (first)
                {
                    SceneWriting.WriteStart(output, schema);
                }

                SceneWriting.WriteSeparator(output, first);
                first = false;
                WriteEntry(scene, i, entry, row, rowWriter);
                entry.Flush();
                entry.Reset();
            }
        }
        finally
        {
            entry.Dispose();
            rowWriter.Dispose();
        }

        if (first && origin == SceneOriginType.Authored)
        {
            SceneWriting.WriteStart(output, schema);
        }

        if (!first || origin == SceneOriginType.Authored)
        {
            SceneWriting.WriteEnd(output);
        }

        return output;
    }

    // The scene's rows of every kind activated, kind by kind: while editing only those of kinds that activate while editing.
    private void ActivateScene(Scene scene)
    {
        ReadOnlySpan<ComponentKind> kinds = _kinds.All;
        ReadOnlySpan<Entity> entities = scene.Entities;
        for (int k = 0; k < kinds.Length; k++)
        {
            ComponentKind kind = kinds[k];
            if (!_playing && !kind.ActivatesWhileEditing)
            {
                continue;
            }

            int count = 0;
            for (int i = 0; i < entities.Length; i++)
            {
                if (!kind.Has(entities[i]))
                {
                    continue;
                }

                if (count == _scratch.Length)
                {
                    Array.Resize(ref _scratch, _scratch.Length * 2);
                }

                _scratch[count] = entities[i];
                count++;
            }

            if (count > 0)
            {
                kind.Activate(new ReadOnlySpan<Entity>(_scratch, 0, count));
            }
        }
    }

    private bool TryLoad(string path, bool apart, out Scene? scene, out string problem)
    {
        scene = null;
        SceneFile? file;
        string? fileProblem;
        if (!_resources.TryLoad(path, out file, out fileProblem))
        {
            problem = fileProblem!;
            return false;
        }

        scene = LoadFile(file!, apart, out problem);
        return scene is not null;
    }

    private Scene? LoadFile(SceneFile file, bool apart, out string problem)
    {
        EntityNames names = _names;
        if (apart)
        {
            names = new EntityNames(_entities, file.Count);
        }

        if (!TryBuild(file, names, out problem))
        {
            return null;
        }

        Scene scene = MakeScene(names, apart);
        LetGo(file);
        return scene;
    }

    // The file's entities in the build, ready to be made; false with the problem.
    private bool TryBuild(SceneFile file, EntityNames names, out string problem)
    {
        _build.Begin(file.Path);
        _build.AddFile(file, SceneOriginType.Authored);
        string? found;
        if (!_build.Finish(names, null, out found) || !IdsAreFree(names, false, out found))
        {
            problem = file.Path + ": " + found;
            return false;
        }

        problem = string.Empty;
        return true;
    }

    // The scene of the build, finished and free of clashes.
    private Scene MakeScene(EntityNames names, bool apart)
    {
        Scene scene = new Scene(_build.Path, names, _build.Count, apart);
        Make(scene);
        if (apart)
        {
            AddApart(scene);
        }
        else
        {
            AddLoaded(scene);
        }

        Activate();

        AddEvent(SceneEventType.Loaded, scene, Tag.None);
        return scene;
    }

    private void MakeSpawned(EntityTemplate template)
    {
        string? problem;
        if (!_build.Finish(_names, null, out problem))
        {
            throw new InvalidOperationException(template.Path + ": " + problem);
        }

        Scene? scene = Main;
        Make(scene);
        if (scene is not null)
        {
            for (int place = 0; place < _build.Count; place++)
            {
                if (_build.Origins[place] != SceneOriginType.Spawned)
                {
                    continue;
                }

                SpawnRecord record = new SpawnRecord();
                record.Template = template.Path;
                record.Root = _build.Ids[place];
                record.Parent = _names.GetId(_build.OuterParents[place]);
                record.Place = _build.Places[place];
                scene.Spawned.Add(record);
            }
        }

        Activate();
    }

    // The build's entities made in one batch, named, read kind by kind, and added to the scene.
    private void Make(Scene? scene)
    {
        int count = _build.Count;
        Span<Entity> made = new Span<Entity>(_build.Entities, 0, count);
        _entities.Create(made);
        EntityNames names = _names;
        bool apart = false;
        if (scene is not null)
        {
            names = scene.Names;
            apart = scene.IsApart;
        }

        for (int place = 0; place < count; place++)
        {
            names.Set(made[place], _build.Ids[place], _build.Names[place]);
            if (scene is not null)
            {
                SceneOriginType origin = _build.Origins[place];
                string? template = null;
                if (origin == SceneOriginType.Authored)
                {
                    template = _build.Templates[place];
                }

                scene.Add(made[place], origin, template);
            }
        }

        ReadOnlySpan<ComponentKind> kinds = _kinds.All;
        for (int k = 0; k < kinds.Length; k++)
        {
            ComponentKind kind = kinds[k];
            BuildKind? rows = _build.FindKind(kind.Name);
            if (rows is null)
            {
                continue;
            }

            if (apart && kind.BelongsToWorld)
            {
                _log.Write(LogLevel.Warning, _build.Path + ": a scene loaded apart takes no " + kind.Name + ", which belongs to the world; its rows were left out.");
                continue;
            }

            ReadRows(kind, rows, names, apart);
        }

        KeepRows(scene);
        _ruleChanges.Move();
        for (int i = 0; i < _build.Problems.Count; i++)
        {
            _log.Write(LogLevel.Warning, _build.Path + ": " + _build.Problems[i]);
        }
    }

    // The rows no table holds once every kind has read: of kinds nobody declared, and those their kinds refused.
    private void KeepRows(Scene? scene)
    {
        for (int i = 0; i < _build.Kinds.Count; i++)
        {
            BuildKind rows = _build.Kinds[i];
            if (rows.Count == 0)
            {
                continue;
            }

            ComponentKind? kind = _kinds.Find(rows.Name);
            if (kind is null && !_kinds.IsLeftOut(rows.Name))
            {
                _log.Write(LogLevel.Warning, _build.Path + ": no part declared the kind '" + rows.Name + "'; its rows are kept as they are.");
            }

            if (scene is null)
            {
                continue;
            }

            if (kind is null)
            {
                scene.AddUnknownKind(rows.Name);
            }

            for (int row = 0; row < rows.Count; row++)
            {
                int place = rows.Places[row];
                if (_build.Origins[place] != SceneOriginType.Authored)
                {
                    continue;
                }

                if (kind is null || !kind.Has(_build.Entities[place]))
                {
                    scene.Kept.Add(new KeptRow(_build.Ids[place], rows.Name, rows.Data[row]));
                }
            }
        }
    }

    // The build's rows of every kind activated, kind by kind: while editing only those of kinds that activate while editing.
    private void Activate()
    {
        ReadOnlySpan<ComponentKind> kinds = _kinds.All;
        for (int k = 0; k < kinds.Length; k++)
        {
            if (!_playing && !kinds[k].ActivatesWhileEditing)
            {
                continue;
            }

            BuildKind? rows = _build.FindKind(kinds[k].Name);
            if (rows is not null)
            {
                ReadOnlySpan<Entity> entities = Gather(rows, kinds[k]);
                kinds[k].Activate(entities);
            }
        }
    }

    // The rows' entities; given the kind, only those whose rows it took.
    private ReadOnlySpan<Entity> Gather(BuildKind rows, ComponentKind? taker)
    {
        if (_scratch.Length < rows.Count)
        {
            Array.Resize(ref _scratch, Math.Max(rows.Count, _scratch.Length * 2));
        }

        int count = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            Entity entity = _build.Entities[rows.Places[i]];
            if (taker is null || taker.Has(entity))
            {
                _scratch[count] = entity;
                count++;
            }
        }

        return new ReadOnlySpan<Entity>(_scratch, 0, count);
    }

    // The entities of every loaded scene with a row of the kind, into _scratch.
    private int GatherLoaded(ComponentKind kind)
    {
        int count = 0;
        for (int s = 0; s < _loadedCount; s++)
        {
            count = GatherScene(kind, _loaded[s], count);
        }

        for (int s = 0; s < _apartCount; s++)
        {
            count = GatherScene(kind, _apart[s], count);
        }

        return count;
    }

    /// <summary>Adds the scene's entities with the kind to the scratch after the count it has; the new count.</summary>
    private int GatherScene(ComponentKind kind, Scene scene, int count)
    {
        ReadOnlySpan<Entity> entities = scene.Entities;
        for (int i = 0; i < entities.Length; i++)
        {
            if (!kind.Has(entities[i]))
            {
                continue;
            }

            if (count == _scratch.Length)
            {
                Array.Resize(ref _scratch, _scratch.Length * 2);
            }

            _scratch[count] = entities[i];
            count++;
        }

        return count;
    }

    /// <summary>The scene forgets the destroyed and remembers the authored ones among them.</summary>
    private static void Forget(Scene scene, ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Entity entity = destroyed[i];
            int row = scene.GetRow(entity);
            if (row < 0)
            {
                continue;
            }

            SceneOriginType origin = scene.GetOrigin(row);
            EntityId id = scene.Names.GetId(entity);
            if (origin == SceneOriginType.Authored || origin == SceneOriginType.Part)
            {
                scene.Destroyed.Add(id);
            }
            else if (origin == SceneOriginType.Spawned)
            {
                ForgetSpawn(scene, id);
            }

            scene.Remove(entity);
        }
    }

    // Whether no living entity has an id of the build; for a travel, those of the loaded scenes, which go, don't count.
    private bool IdsAreFree(EntityNames names, bool travelling, out string? problem)
    {
        for (int place = 0; place < _build.Count; place++)
        {
            Entity holder = names.Find(_build.Ids[place]);
            if (!holder.IsNone && !(travelling && FindScene(holder) is not null))
            {
                problem = "an entity with the id " + _build.Ids[place].ToString() + " is loaded already.";
                return false;
            }
        }

        problem = null;
        return true;
    }

    // To the scene the job read.
    private void DoTravel(Tag arrival)
    {
        string path = _reading.Path;
        SceneFile? file = _reading.File;
        string? problem = _reading.Problem;
        _reading.Clear();
        if (file is null)
        {
            _log.Write(LogLevel.Error, "No travel: " + problem);
            return;
        }

        List<Entity> carried = new List<Entity>();
        HashSet<EntityId> carriedIds = new HashSet<EntityId>();
        for (int i = 0; i < _travellers.Count; i++)
        {
            Entity traveller = _travellers[i];
            if (_entities.IsAlive(traveller) && !carried.Contains(traveller))
            {
                Carry(traveller, carried);
            }
        }

        for (int i = 0; i < carried.Count; i++)
        {
            EntityId id = _names.GetId(carried[i]);
            if (!id.IsNone)
            {
                carriedIds.Add(id);
            }
        }

        _build.Begin(path);
        _build.AddFile(file, SceneOriginType.Authored);
        _build.LeaveOut(carriedIds);
        if (!_build.Finish(_names, carried, out problem) || !IdsAreFree(_names, true, out problem))
        {
            _log.Write(LogLevel.Error, "No travel: " + path + ": " + problem);
            return;
        }

        for (int i = 0; i < carried.Count; i++)
        {
            Entity entity = carried[i];
            if (_transforms.Has(entity))
            {
                Entity parent = _transforms.GetParent(entity);
                if (!parent.IsNone && !carried.Contains(parent))
                {
                    MoveToTop(entity);
                }
            }

            for (int s = 0; s < _loadedCount; s++)
            {
                _loaded[s].Remove(entity);
            }
        }

        UnloadAll();
        Scene scene = MakeScene(_names, false);
        for (int i = 0; i < carried.Count; i++)
        {
            scene.Add(carried[i], SceneOriginType.Carried, null);
        }

        scene.Destroyed.AddRange(_build.LeftOutIds);
        for (int i = 0; i < _build.LeftOut.Count; i++)
        {
            LeftOutEntry entry = _build.LeftOut[i];
            PlaceAsAuthored(in entry);
        }

        if (!arrival.IsNone)
        {
            PlaceAtArrival(scene, arrival, carried);
        }

        AddEvent(SceneEventType.Travelled, scene, arrival);
        LetGo(file);
    }

    // A scene's file is read again when it is asked for again, so its text and rows are not kept beside the entities made of them.
    private void LetGo(SceneFile file)
    {
        _build.Begin(string.Empty);
        _resources.Forget(file.Path, file);
    }

    // The entity let go of its parent, standing where it stood.
    private void MoveToTop(Entity entity)
    {
        Vector3 position = _transforms.GetWorldPosition(entity);
        Quaternion rotation = _transforms.GetWorldRotation(entity);
        _transforms.SetParent(entity, Entity.None);
        _transforms.SetWorld(entity, position, rotation);
    }

    // The carried entity put where the file's entry it stands in for would have stood; one under another carried stays there.
    private void PlaceAsAuthored(in LeftOutEntry entry)
    {
        Entity entity = _names.Find(entry.Id);
        if (!_transforms.Has(entity) || !_transforms.GetParent(entity).IsNone)
        {
            return;
        }

        Transform place = _transforms.GetLocal(entity);
        place.Position = entry.Place.Position;
        place.Rotation = entry.Place.Rotation;
        Entity parent = _names.Find(entry.Parent);
        if (!_transforms.Has(parent))
        {
            _transforms.SetLocal(entity, in place);
            return;
        }

        _transforms.SetParent(entity, parent);
        _transforms.SetLocal(entity, in place);
        MoveToTop(entity);
    }

    // The entity and everything under it, parents before children.
    private void Carry(Entity entity, List<Entity> carried)
    {
        carried.Add(entity);
        if (!_transforms.Has(entity))
        {
            return;
        }

        Entity child = _transforms.GetFirstChild(entity);
        while (!child.IsNone)
        {
            Carry(child, carried);
            child = _transforms.GetNextSibling(child);
        }
    }

    private void PlaceAtArrival(Scene scene, Tag arrival, List<Entity> carried)
    {
        ReadOnlySpan<Entity> entities = scene.Entities;
        Entity point = Entity.None;
        for (int i = 0; i < entities.Length; i++)
        {
            if (_entityTags.Has(entities[i], arrival) && _transforms.Has(entities[i]))
            {
                point = entities[i];
                break;
            }
        }

        if (point.IsNone)
        {
            _log.Write(LogLevel.Warning, scene.Path + ": no entity carries the arrival; the travellers stay where they were.");
            return;
        }

        Vector3 position = _transforms.GetWorldPosition(point);
        Quaternion rotation = _transforms.GetWorldRotation(point);
        for (int i = 0; i < carried.Count; i++)
        {
            Entity entity = carried[i];
            if (_transforms.Has(entity) && _transforms.GetParent(entity).IsNone)
            {
                _transforms.SetWorld(entity, position, rotation);
            }
        }
    }

    private void WriteEntry(Scene scene, int row, Utf8JsonWriter entry, ArrayBufferWriter<byte> rowBuffer, Utf8JsonWriter rowWriter)
    {
        Entity entity = scene.Entities[row];
        EntityId id = _names.GetId(entity);
        string? templatePath = scene.GetTemplate(row);
        EntityTemplate? template = null;
        if (templatePath is not null)
        {
            string? problem;
            TryGetTemplate(templatePath, out template, out problem);
        }

        entry.WriteStartObject();
        entry.WriteString("id", id.ToString());
        string name = _names.GetName(entity);
        if (name.Length > 0)
        {
            entry.WriteString("name", name);
        }

        if (_transforms.Has(entity))
        {
            Entity parent = _transforms.GetParent(entity);
            EntityId parentId = _names.GetId(parent);
            if (!parentId.IsNone)
            {
                entry.WriteString("parent", parentId.ToString());
            }
        }

        if (templatePath is not null)
        {
            entry.WriteString("template", templatePath);
        }

        ReadOnlySpan<ComponentKind> kinds = _kinds.All;
        for (int k = 0; k < kinds.Length; k++)
        {
            ComponentKind kind = kinds[k];
            if (!kind.Has(entity))
            {
                continue;
            }

            rowBuffer.Clear();
            rowWriter.Reset();
            kind.Write(entity, rowWriter);
            rowWriter.Flush();
            Utf8JsonReader reader = new Utf8JsonReader(rowBuffer.WrittenSpan);
            JsonElement value = JsonElement.ParseValue(ref reader);
            WriteRow(entry, kind.Name, value, template);
        }

        for (int i = 0; i < scene.Kept.Count; i++)
        {
            KeptRow kept = scene.Kept[i];
            if (kept.Entity != id)
            {
                continue;
            }

            // A row given since by code is written already, in place of the one refused.
            ComponentKind? kind = _kinds.Find(kept.Kind);
            if (kind is null || !kind.Has(entity))
            {
                WriteRow(entry, kept.Kind, kept.Data, template);
            }
        }

        entry.WriteEndObject();
    }

    // A placed copy's row is written as what differs from its template's, and not at all when nothing does.
    private void WriteRow(Utf8JsonWriter entry, string kind, JsonElement value, EntityTemplate? template)
    {
        if (template is not null)
        {
            JsonElement under = TemplateRootRow(template, kind, 0);
            if (under.ValueKind != JsonValueKind.Undefined)
            {
                JsonElement? changed = JsonFiles.Diff(under, value);
                if (!changed.HasValue)
                {
                    return;
                }

                value = changed.Value;
            }
        }

        entry.WritePropertyName(kind);
        value.WriteTo(entry);
    }

    // A template root's row of the kind, laid over the row of the template it was placed from; undefined when it has none.
    private JsonElement TemplateRootRow(EntityTemplate template, string kind, int depth)
    {
        JsonElement row = template.File.GetRow(template.RootEntry, kind);
        string? inner = template.File.Templates[template.RootEntry];
        if (inner is null || depth > 16)
        {
            return row;
        }

        EntityTemplate? under;
        string? problem;
        if (!TryGetTemplate(inner, out under, out problem))
        {
            return row;
        }

        JsonElement below = TemplateRootRow(under!, kind, depth + 1);
        if (below.ValueKind == JsonValueKind.Undefined)
        {
            return row;
        }

        if (row.ValueKind == JsonValueKind.Undefined)
        {
            return below;
        }

        return JsonFiles.Merge(below, row);
    }

    private EntityId NextSpawnId()
    {
        _spawnCount++;
        EntityId count = new EntityId(_spawnCount);
        return SpawnSeed.Combine(count);
    }

    private static void ForgetSpawn(Scene scene, EntityId root)
    {
        for (int i = 0; i < scene.Spawned.Count; i++)
        {
            if (scene.Spawned[i].Root == root)
            {
                scene.Spawned.RemoveAt(i);
                return;
            }
        }
    }

    private void AddLoaded(Scene scene)
    {
        if (_loadedCount == _loaded.Length)
        {
            Array.Resize(ref _loaded, _loadedCount * 2);
        }

        _loaded[_loadedCount] = scene;
        _loadedCount++;
    }

    private void AddApart(Scene scene)
    {
        if (_apartCount == _apart.Length)
        {
            Array.Resize(ref _apart, _apartCount * 2);
        }

        _apart[_apartCount] = scene;
        _apartCount++;
    }

    private static void TakeOut(Scene[] scenes, ref int count, Scene scene)
    {
        int at = Array.IndexOf(scenes, scene, 0, count);
        for (int i = at; i < count - 1; i++)
        {
            scenes[i] = scenes[i + 1];
        }

        count--;
        scenes[count] = null!;
    }

    private void AddEvent(SceneEventType type, Scene scene, Tag arrival)
    {
        if (_pendingCount == _pending.Length)
        {
            Array.Resize(ref _pending, _pendingCount * 2);
        }

        _pending[_pendingCount] = new SceneEvent(type, scene, arrival);
        _pendingCount++;
    }

    // The events added since the last call join the published list.
    private void Publish()
    {
        if (_events.Length < _eventCount + _pendingCount)
        {
            Array.Resize(ref _events, Math.Max(_events.Length * 2, _eventCount + _pendingCount));
        }

        Array.Copy(_pending, 0, _events, _eventCount, _pendingCount);
        _eventCount += _pendingCount;
        Array.Clear(_pending, 0, _pendingCount);
        _pendingCount = 0;
    }
}
