using System.Text.Json;
using System.Text.Json.Nodes;

using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Scenes;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Runtime.Saves;

/// <summary>
/// Writes the game to save slots and reads it back: the facts, which hold quests, knowledge and standing (but not the app facts), the <see cref="SaveStates"/>
/// of every <see cref="Saveable"/> entity (those gone when saving are destroyed when loading) and of the game as a whole; modules
/// that need to follow a load handle <see cref="Loading"/> and <see cref="Loaded"/>. With <see cref="SceneTravel"/> it also keeps the
/// scenes the game left as they were left, carries travellers' state to the next scene, and loads by travelling to the save's scene,
/// so the world is spawned anew before the save is read back. Each slot is a <c>.fvsave</c> JSON file in the settings' folder, with
/// its picture beside it (<see cref="GetPicturePath"/>), which the host takes of the scene once the save is written.
/// </summary>
public sealed partial class SaveSystem
{
    public const string Extension = ".fvsave";

    public const string PictureExtension = ".jpg";

    private static readonly QueryDescription Saveables = new QueryDescription().WithAll<Saveable>();
    private static readonly QueryDescription Travellers = new QueryDescription().WithAll<Saveable, Traveller>();

    private readonly World _world;
    private readonly EntityLifecycle _lifecycle;
    private readonly SaveStates _states;
    private readonly HashSet<string> _started = [];
    private readonly IFactDatabase _facts;
    private readonly WorldClock _clock;
    private readonly SaveSettings _settings;
    private readonly ILogger<SaveSystem> _logger;
    private readonly HashSet<Tag> _blocks = [];
    private Dictionary<string, SavedScene> _visited = [];
    private Dictionary<string, Dictionary<string, JsonNode>> _carried = [];
    private SceneTravel? _travel;
    private bool _loading;
    private TimeSpan _total;
    private TimeSpan _totalAtLoad;
    private TimeSpan _loadedPlayTime;

    public SaveSystem(Game game, SaveSettings settings)
    {
        _world = game.World;
        _lifecycle = game.Lifecycle;
        _states = game.SaveStates;
        _facts = game.Facts;
        _clock = game.Clock;
        game.Lifecycle.OnActivate((Entity _, ref Saveable saveable) => _started.Add(saveable.Id));
        _settings = settings;
        _logger = game.LoggerFactory.CreateLogger<SaveSystem>();
        game.Loop.Update += time => _total = time.Total;
        SceneTravel? travel = game.Services.GetService<SceneTravel>();
        if (travel is not null)
        {
            Follow(travel);
        }
    }

    /// <summary>Raised once a save has been read, before the game travels to its scene and reads it back, so modules can let go of what they run.</summary>
    public event Action<SaveGame>? Loading;

    /// <summary>Raised after a save is read and the facts and states are back.</summary>
    public event Action<SaveGame>? Loaded;

    /// <summary>Raised as a save is written, before it reaches the disk, so the game can tell what it is about (its title and line).</summary>
    public event Action<SaveMetadata>? Describing;

    /// <summary>Raised once a save is on the disk.</summary>
    public event Action<SaveMetadata>? Saved;

    /// <summary>How long the game has been played, over every load.</summary>
    public TimeSpan PlayTime => _loadedPlayTime + (_total - _totalAtLoad);

    /// <summary>False while anything blocks saving, such as a conversation.</summary>
    public bool CanSave => _blocks.Count == 0;

    public SaveGame? LastLoaded { get; private set; }

    /// <summary>
    /// The save this game was last written to or loaded from, whose play time tells how much play a step back to it would lose; null
    /// for a game never saved since it started.
    /// </summary>
    public SaveMetadata? LastSaved { get; private set; }

    /// <summary>Blocks saving for a reason until it is removed; each reason shows as an app fact (<c>App.Save.Block.Dialogue</c>).</summary>
    public void AddBlock(Tag reason)
    {
        _blocks.Add(reason);
        AppFacts.Hold(_facts, reason, held: true);
    }

    public void RemoveBlock(Tag reason)
    {
        _blocks.Remove(reason);
        AppFacts.Hold(_facts, reason, held: false);
    }

    public bool Save(string slot, SaveKind kind = SaveKind.Manual) => Write(slot, kind);

    public bool SaveCheckpoint() => Write(_settings.CheckpointSlot, SaveKind.Automatic);

    public bool LoadCheckpoint() => Load(_settings.CheckpointSlot);

    /// <summary>Keeps the scenes the travel leaves and carries its travellers along; <c>AddSceneTravel</c> and <c>AddSaves</c> call it.</summary>
    public void Follow(SceneTravel travel)
    {
        if (_travel is not null)
        {
            throw new InvalidOperationException("The saves already follow a scene travel.");
        }

        _travel = travel;
        travel.Leaving += HandleLeaving;
        travel.Arriving += HandleArriving;
    }

    /// <summary>Restores the slot; false when it is missing, unreadable or from a newer version, leaving the game as it was.</summary>
    public bool Load(string slot)
    {
        if (!TryGetPath(slot, out string path) || !File.Exists(path))
        {
            return false;
        }

        SaveGame? save = Read(path);
        if (save is null)
        {
            return false;
        }

        if (save.Metadata.Version > SaveGame.CurrentVersion)
        {
            LogNewer(slot, save.Metadata.Version);
            return false;
        }

        Restore(save, anew: false);
        return true;
    }

    /// <summary>
    /// Starts the game anew in a scene, as New game does, read in as a load of a save that holds nothing (<see cref="Loading"/> and
    /// <see cref="Loaded"/> are raised): the scenes left and the travellers carried are forgotten, the facts go back to their defaults
    /// (and the clock with them), the play time starts at nothing, and the scene starts as it is.
    /// </summary>
    public void StartNew(string scene)
    {
        SaveGame blank = new() { Scene = scene };
        blank.Metadata.Version = SaveGame.CurrentVersion;
        Restore(blank, anew: true);
    }

    /// <summary>Deletes the slot and its picture; false when there is no such slot.</summary>
    public bool Delete(string slot)
    {
        if (!TryGetPath(slot, out string path) || !File.Exists(path))
        {
            return false;
        }

        File.Delete(path);
        DeletePicture(slot);
        return true;
    }

    /// <summary>Where the slot's picture lies, beside it, whether it has one yet or not; null for a slot name that isn't a plain file name.</summary>
    public string? GetPicturePath(string slot)
    {
        if (!TryGetPath(slot, out string path))
        {
            return null;
        }

        return Path.ChangeExtension(path, PictureExtension);
    }

    /// <summary>The metadata of every readable slot, newest first.</summary>
    public IReadOnlyList<SaveMetadata> GetSlots()
    {
        List<SaveMetadata> slots = [];
        if (!Directory.Exists(_settings.Folder))
        {
            return slots;
        }

        foreach (string path in Directory.EnumerateFiles(_settings.Folder, "*" + Extension))
        {
            SaveGame? save = Read(path);
            if (save is not null)
            {
                slots.Add(save.Metadata);
            }
        }

        slots.Sort(static (first, second) =>
        {
            int byTime = second.Timestamp.CompareTo(first.Timestamp);
            if (byTime != 0)
            {
                return byTime;
            }

            return second.PlayTime.CompareTo(first.PlayTime);
        });
        return slots;
    }

    private bool Write(string slot, SaveKind kind)
    {
        if (!CanSave || !TryGetPath(slot, out string path))
        {
            return false;
        }

        SaveGame save = new();
        save.Metadata.Version = SaveGame.CurrentVersion;
        save.Metadata.Slot = slot;
        save.Metadata.Timestamp = DateTimeOffset.Now;
        save.Metadata.PlayTime = PlayTime;
        save.Metadata.Kind = kind;
        save.Metadata.Day = _clock.Day;
        save.Metadata.Hour = _clock.Hour;
        Describing?.Invoke(save.Metadata);
        foreach ((Tag tag, int value) in _facts.AllFacts)
        {
            if (!AppFacts.Contains(tag))
            {
                save.Facts[tag.Name] = value;
            }
        }

        save.Scene = _travel?.Current ?? string.Empty;
        WriteEntities(save.Entities, save.Destroyed, withTravellers: true);
        foreach ((string scene, SavedScene left) in _visited)
        {
            save.Scenes[scene] = left;
        }

        WriteGlobals(save);
        Directory.CreateDirectory(_settings.Folder);
        string temporary = path + ".tmp";
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(save, SavesJsonContext.Default.SaveGame);
        File.WriteAllBytes(temporary, bytes);
        File.Move(temporary, path, overwrite: true);
        DeletePicture(slot);
        LastSaved = save.Metadata;
        Saved?.Invoke(save.Metadata);
        return true;
    }

    /// <summary>Deletes the picture of the slot's last save, if it has one; a picture that can't be deleted is logged and left.</summary>
    private void DeletePicture(string slot)
    {
        string? picture = GetPicturePath(slot);
        if (picture is null || !File.Exists(picture))
        {
            return;
        }

        try
        {
            File.Delete(picture);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogPictureKept(picture, exception.Message);
        }
    }

    /// <summary>Puts the game back as the save holds it, or as a new game starts with <paramref name="anew"/>: the facts at their defaults.</summary>
    private void Restore(SaveGame save, bool anew)
    {
        Loading?.Invoke(save);
        TravelTo(save);
        if (anew)
        {
            _facts.ResetToDefaults();
        }
        else
        {
            Dictionary<Tag, int> facts = [];
            foreach ((string name, int value) in save.Facts)
            {
                Tag tag = new(name);
                facts[tag] = value;
            }

            _facts.RestoreFacts(facts);
        }

        _visited = new Dictionary<string, SavedScene>(save.Scenes);
        _carried = [];
        ReadEntities(save.Entities, save.Destroyed);
        ReadGlobals(save);
        _loadedPlayTime = save.Metadata.PlayTime;
        _totalAtLoad = _total;
        LastLoaded = anew ? null : save;
        LastSaved = anew ? null : save.Metadata;
        Loaded?.Invoke(save);
    }

    /// <summary>Respawns the save's scene, or the scene loaded when the save names none, so nothing from before the load lingers.</summary>
    private void TravelTo(SaveGame save)
    {
        if (_travel is null)
        {
            return;
        }

        string? scene = save.Scene.Length > 0 ? save.Scene : _travel.Current;
        if (scene is null)
        {
            return;
        }

        _loading = true;
        try
        {
            _travel.Travel(scene);
        }
        finally
        {
            _loading = false;
        }
    }

    private void HandleLeaving(string scene)
    {
        if (!_loading)
        {
            SavedScene left = new();
            WriteEntities(left.Entities, left.Destroyed, withTravellers: false);
            _visited[scene] = left;
            _carried = [];
            foreach ((Entity entity, string id) in FindSaveables(Travellers))
            {
                _carried[id] = WriteEntity(entity);
            }
        }

        _started.Clear();
    }

    private void HandleArriving(string scene)
    {
        if (_loading)
        {
            return;
        }

        if (_visited.Remove(scene, out SavedScene? left))
        {
            ReadEntities(left.Entities, left.Destroyed);
        }

        ReadEntities(_carried, []);
        _carried = [];
    }

    /// <summary>Writes the state of the saveable entities by id, and the ids of those started here and gone since, into the collections.</summary>
    private void WriteEntities(Dictionary<string, Dictionary<string, JsonNode>> entities, List<string> destroyed, bool withTravellers)
    {
        HashSet<string> alive = [];
        foreach ((Entity entity, string id) in FindSaveables(Saveables))
        {
            alive.Add(id);
            if (!withTravellers && _world.Has<Traveller>(entity))
            {
                continue;
            }

            entities[id] = WriteEntity(entity);
        }

        foreach (string id in _started)
        {
            if (!alive.Contains(id))
            {
                destroyed.Add(id);
            }
        }
    }

    private Dictionary<string, JsonNode> WriteEntity(Entity entity)
    {
        Dictionary<string, JsonNode> states = [];
        foreach (SaveState state in _states.States)
        {
            JsonNode? node = state.Write(entity);
            if (node is not null)
            {
                states[state.Key] = node;
            }
        }

        return states;
    }

    private void WriteGlobals(SaveGame save)
    {
        foreach (GlobalSaveState state in _states.Globals)
        {
            JsonNode? node = state.Write();
            if (node is not null)
            {
                save.States[state.Key] = node;
            }
        }
    }

    /// <summary>Destroys the saveable entities listed as gone and reads the others' states back, by id.</summary>
    private void ReadEntities(Dictionary<string, Dictionary<string, JsonNode>> entities, IEnumerable<string> gone)
    {
        HashSet<string> destroyed = [.. gone];
        foreach ((Entity entity, string id) in FindSaveables(Saveables))
        {
            if (destroyed.Contains(id))
            {
                _lifecycle.Destroy(_world, entity);
                continue;
            }

            if (!entities.TryGetValue(id, out Dictionary<string, JsonNode>? states))
            {
                continue;
            }

            foreach (SaveState state in _states.States)
            {
                states.TryGetValue(state.Key, out JsonNode? node);
                state.Read(entity, node);
            }
        }
    }

    private void ReadGlobals(SaveGame save)
    {
        foreach (GlobalSaveState state in _states.Globals)
        {
            save.States.TryGetValue(state.Key, out JsonNode? node);
            state.Read(node);
        }
    }

    /// <summary>The saveable entities the query finds with an id.</summary>
    private List<(Entity Entity, string Id)> FindSaveables(in QueryDescription query)
    {
        List<(Entity, string)> found = [];
        _world.Query(in query, (Entity entity, ref Saveable saveable) =>
        {
            if (saveable.Id.Length > 0)
            {
                found.Add((entity, saveable.Id));
            }
        });
        return found;
    }

    private SaveGame? Read(string path)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            return JsonSerializer.Deserialize(bytes, SavesJsonContext.Default.SaveGame);
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            LogUnreadable(path, exception.Message);
            return null;
        }
    }

    /// <summary>The slot's file; false for a name that isn't a plain file name, so a slot can't leave the folder.</summary>
    private bool TryGetPath(string slot, out string path)
    {
        path = "";
        if (slot.Length == 0 || slot != Path.GetFileName(slot) || slot.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || slot.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        path = Path.Combine(_settings.Folder, slot + Extension);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The save {Path} can't be read: {Reason}")]
    private partial void LogUnreadable(string path, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The save {Slot} is from version {Version}, newer than this game's.")]
    private partial void LogNewer(string slot, int version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The picture {Path} can't be deleted: {Reason}")]
    private partial void LogPictureKept(string path, string reason);
}
