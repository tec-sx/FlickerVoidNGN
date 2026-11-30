using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Audio.Sounds;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>
/// The project's groups of sounds, from which a layer picks its clips: tags under <c>Sound</c>, each sound in at most one. A sound
/// keeps its group in its <c>.fvsound</c>; a sound file joins one through the sound that lists it, or one written beside it.
/// </summary>
public sealed class SoundGroups
{
    public const string Root = "Sound";

    /// <summary>The name a field shows for no group.</summary>
    public const string NoGroup = "No group";

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private readonly MusicEditorServices _services;
    private readonly Dictionary<string, Tag> _groups = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _owners = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _wrappers = new(StringComparer.OrdinalIgnoreCase);
    private List<string> _choices = [NoGroup];

    public SoundGroups(MusicEditorServices services)
    {
        _services = services;
        Refresh();
    }

    /// <summary>Raised when a sound changed group or a group was added, renamed or deleted.</summary>
    public event Action? Changed;

    /// <summary>The groups declared in the project, by name.</summary>
    public IReadOnlyList<Tag> All
    {
        get
        {
            string prefix = $"{Root}.";
            return _services.Tags.Names
                .Where(name => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.OrdinalIgnoreCase)
                .Select(name => new Tag(name))
                .ToList();
        }
    }

    /// <summary>The groups by name after the choice of none, as fields list them: the same list until the groups change.</summary>
    public IReadOnlyList<string> Choices
    {
        get
        {
            List<string> choices = [NoGroup, .. All.Select(NameOf)];
            if (!choices.SequenceEqual(_choices))
            {
                _choices = choices;
            }

            return _choices;
        }
    }

    /// <summary>The name a group is shown by: its tag after <c>Sound.</c>.</summary>
    public static string NameOf(Tag group)
    {
        string prefix = $"{Root}.";
        if (group.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return group.Name[prefix.Length..];
        }

        return group.Name;
    }

    /// <summary>Reads again which sound files the project's sounds list and the group of each.</summary>
    public void Refresh()
    {
        _groups.Clear();
        _owners.Clear();
        _wrappers.Clear();
        foreach (string path in _services.Sounds())
        {
            if (!IsSound(path) || ReadObject(path) is not { } sound)
            {
                continue;
            }

            _groups[path] = ReadGroup(sound);
            if (sound["files"] is not JsonArray files)
            {
                continue;
            }

            if (files.Count == 1 && files[0] is JsonValue only && only.GetValueKind() == JsonValueKind.String && IsBeside(path, only.GetValue<string>()))
            {
                _wrappers.Add(path);
            }

            foreach (JsonNode? file in files)
            {
                if (file?.GetValueKind() == JsonValueKind.String)
                {
                    _owners.TryAdd(file.GetValue<string>(), path);
                }
            }
        }
    }

    /// <summary>The sound written beside a sound file only to give it a group, which goes with the file; null when it has none.</summary>
    public string? WrapperOf(string file)
    {
        if (_owners.TryGetValue(file, out string? owner) && _wrappers.Contains(owner))
        {
            return owner;
        }

        return null;
    }

    /// <summary>The group of a sound, or of the sound that lists a sound file; none when it is in none.</summary>
    public Tag GroupOf(string path)
    {
        string? sound = FindSound(path);
        if (sound is null)
        {
            return Tag.None;
        }

        return _groups.GetValueOrDefault(sound);
    }

    public int CountIn(Tag group) => SoundsIn(group).Count;

    /// <summary>
    /// The project's sounds as the Sounds list shows them, in a group or all for none: sound files and sounds, but not a sound that
    /// only holds the group of the one file beside it.
    /// </summary>
    public IReadOnlyList<string> SoundsIn(Tag group)
    {
        IEnumerable<string> sounds = _services.Sounds().Where(path => !_wrappers.Contains(path));
        if (group.IsValid)
        {
            sounds = sounds.Where(path => GroupOf(path) == group);
        }

        return sounds.ToList();
    }

    public GroupTick TickOf(IReadOnlyCollection<string> paths, Tag group)
    {
        int inGroup = paths.Count(path => GroupOf(path) == group);
        if (inGroup == 0)
        {
            return GroupTick.None;
        }

        return inGroup == paths.Count ? GroupTick.All : GroupTick.Some;
    }

    /// <summary>Puts sounds in a group, taking them out of the one they were in; none takes them out of any.</summary>
    public void SetGroup(IReadOnlyCollection<string> paths, Tag group)
    {
        foreach (string path in paths)
        {
            string? sound = FindSound(path);
            if (sound is null)
            {
                if (group.IsValid)
                {
                    WriteBeside(path, group);
                }

                continue;
            }

            if (ReadObject(sound) is not { } json)
            {
                continue;
            }

            if (group.IsValid)
            {
                json["group"] = group.Name;
            }
            else
            {
                json.Remove("group");
            }

            Write(sound, json);
        }

        Refresh();
        Changed?.Invoke();
    }

    /// <summary>Declares a group by its name; none when the name is empty.</summary>
    public Tag AddGroup(string name)
    {
        string trimmed = name.Trim();
        if (trimmed.Length == 0)
        {
            return Tag.None;
        }

        Tag group = new($"{Root}.{trimmed}");
        _services.Tags.Add(group.Name);
        Changed?.Invoke();
        return group;
    }

    /// <summary>The names of the arrangement's layers that pick their clips or fills from a group.</summary>
    public IReadOnlyList<string> LayersUsing(Tag group, MusicArrangement arrangement)
    {
        return arrangement.Layers.Where(layer => layer.Group == group || layer.FillGroup == group).Select(layer => layer.Name).ToList();
    }

    /// <summary>Takes a group off its sounds and the arrangement's layers and forgets it; false, with why, when the project's files refuse.</summary>
    public bool DeleteGroup(Tag group, MusicArrangement arrangement, out string? why)
    {
        IReadOnlyList<string> members = SoundsIn(group);
        SetGroup(members, Tag.None);
        foreach (MusicLayer layer in arrangement.Layers)
        {
            if (layer.Group == group)
            {
                layer.Group = Tag.None;
            }

            if (layer.FillGroup == group)
            {
                layer.FillGroup = Tag.None;
            }
        }

        bool removed = _services.Tags.Remove(group.Name, out why);
        Changed?.Invoke();
        return removed;
    }

    /// <summary>Renames a group in the project's files, its sounds and the arrangement's layers; false, with why, when the name is taken.</summary>
    public bool RenameGroup(Tag group, string name, MusicArrangement arrangement, out string? why)
    {
        IReadOnlyList<string> members = SoundsIn(group);
        Tag renamed = new($"{Root}.{name.Trim()}");
        if (!_services.Tags.Rename(group.Name, renamed.Name, out why))
        {
            return false;
        }

        foreach (MusicLayer layer in arrangement.Layers)
        {
            if (layer.Group == group)
            {
                layer.Group = renamed;
            }

            if (layer.FillGroup == group)
            {
                layer.FillGroup = renamed;
            }
        }

        SetGroup(members, renamed);
        return true;
    }

    /// <summary>How many clips and fills use a sound outside a layer: on the arrangement's other layers and in the project's other arrangements.</summary>
    public int CountClipsUsing(string sound, MusicArrangement arrangement, string arrangementPath, MusicLayer? except)
    {
        int count = 0;
        foreach (MusicLayer layer in arrangement.Layers)
        {
            if (layer == except)
            {
                continue;
            }

            count += layer.Clips.Count(clip => SamePath(clip.Sound, sound));
            count += layer.Fills.Count(fill => SamePath(fill.Sound, sound));
        }

        foreach (string path in _services.Cues())
        {
            if (!SamePath(path, arrangementPath) && ReadObject(path) is { } other)
            {
                count += CountIn(other, sound);
            }
        }

        return count;
    }

    private static int CountIn(JsonObject arrangement, string sound)
    {
        if (arrangement["layers"] is not JsonArray layers)
        {
            return 0;
        }

        int count = 0;
        foreach (JsonNode? layer in layers)
        {
            count += CountSounds(layer?["clips"], sound);
            count += CountSounds(layer?["fills"], sound);
        }

        return count;
    }

    private static int CountSounds(JsonNode? items, string sound)
    {
        if (items is not JsonArray array)
        {
            return 0;
        }

        return array.Count(item => item?["sound"] is JsonValue value && value.GetValueKind() == JsonValueKind.String && SamePath(value.GetValue<string>(), sound));
    }

    private static bool SamePath(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a sound file sits beside a sound with its name, as one written to hold its group.</summary>
    private static bool IsBeside(string sound, string file)
    {
        string stem = Path.ChangeExtension(sound, null);
        return string.Equals(stem, Path.ChangeExtension(file, null), StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSound(string path) => path.EndsWith(SoundDefinition.Extension, StringComparison.OrdinalIgnoreCase);

    private static Tag ReadGroup(JsonObject sound)
    {
        if (sound["group"] is JsonValue value && value.GetValueKind() == JsonValueKind.String)
        {
            return new Tag(value.GetValue<string>());
        }

        return Tag.None;
    }

    private string? FindSound(string path)
    {
        if (IsSound(path))
        {
            return path;
        }

        return _owners.GetValueOrDefault(path);
    }

    /// <summary>Writes a sound beside a sound file listing it, in a group, heard as it is on the music bus.</summary>
    private void WriteBeside(string file, Tag group)
    {
        string path = FreeSoundPath(file);
        int depth = path.Count(letter => letter == '/');
        string up = string.Concat(Enumerable.Repeat("../", depth));
        JsonObject sound = new()
        {
            ["$schema"] = $"{up}.schemas/data.schema.json",
            ["files"] = new JsonArray(file),
            ["bus"] = "Music",
            ["spatial"] = false,
            ["group"] = group.Name,
        };
        Write(path, sound);
    }

    /// <summary>The sound file's name with the sound's extension, numbered when a sound of that name lists other files.</summary>
    private string FreeSoundPath(string file)
    {
        string stem = Path.ChangeExtension(file, null);
        string path = stem + SoundDefinition.Extension;
        int number = 2;
        while (_services.ReadFile(path) is not null)
        {
            path = $"{stem} {number}{SoundDefinition.Extension}";
            number++;
        }

        return path;
    }

    private JsonObject? ReadObject(string path)
    {
        byte[]? bytes = _services.ReadFile(path);
        if (bytes is null)
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(bytes) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void Write(string path, JsonObject json)
    {
        string text = json.ToJsonString(Indented) + Environment.NewLine;
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        _services.WriteFile?.Invoke(path, bytes);
    }
}
