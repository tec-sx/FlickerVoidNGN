using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Entities;

/// <summary>
/// What a table tells the Framework about itself, so that scenes, saves and tools can handle a kind of component they know nothing
/// else about: its name in scene files, its place in the reading order, and how to read, write, save and remove its rows.
/// </summary>
public abstract class ComponentKind
{
    /// <summary>The key in scene files, such as "rigidBody".</summary>
    public readonly string Name;

    /// <summary>Kinds are read in this order, lowest first, so a body finds its transform already there.</summary>
    public readonly int Order;

    /// <summary>
    /// Whether its rows are activated as their scenes load while editing too, when the game never plays, such as a scene's day light
    /// that the editor shows; Play and Stop leave them active.
    /// </summary>
    public bool ActivatesWhileEditing;

    /// <summary>
    /// Whether its rows act on the world the game plays in, such as a body, an area or a sound; a scene loaded apart, a menu's stage,
    /// takes none of them.
    /// </summary>
    public bool BelongsToWorld;

    /// <summary>
    /// Whether a row read while its entity has one takes that one's place, or takes it away when it can't be used, so an edit keeps what
    /// was made of it; of any other kind the old row is removed first.
    /// </summary>
    public bool ReadsOver;

    /// <summary>Whether its rows may be any value, such as a list; a row of any other kind that is no object is told and never reaches it.</summary>
    public bool ReadsAnyValue;

    /// <summary>
    /// Whether its system sets the place of the entities with its rows, such as a fitting its building stands in its opening; tools
    /// show such an entity where the game puts it and never move it.
    /// </summary>
    public bool PlacesEntity;

    private readonly Dictionary<string, string[]> _choices = new Dictionary<string, string[]>(StringComparer.Ordinal);
    private readonly Dictionary<string, string[]> _files = new Dictionary<string, string[]>(StringComparer.Ordinal);
    private const int MaxKeyLength = 64;
    private readonly Dictionary<string, double[]> _ranges = new Dictionary<string, double[]>(StringComparer.Ordinal);
    private readonly HashSet<string> _whole = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> _entities = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> _namedTags = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<string> _excluded = new List<string>();
    private string _start = string.Empty;
    private string _defaults = string.Empty;

    protected ComponentKind(string name, int order)
    {
        Name = name;
        Order = order;
    }

    /// <summary>Names the words a text field of the kind's rows takes, by the field's key, the default first; tools offer them.</summary>
    public void SetChoices(string key, string[] words)
    {
        _choices[key] = words;
    }

    /// <summary>The words the text field with the key takes, as <see cref="SetChoices"/> named them; false for a free text.</summary>
    public bool TryGetChoices(string key, out string[] words)
    {
        string[]? found;
        if (_choices.TryGetValue(key, out found))
        {
            words = found;
            return true;
        }

        words = Array.Empty<string>();
        return false;
    }

    /// <summary>Names the file types a text field of the kind's rows names a content file of, such as <c>.slactor</c>; tools offer the files.</summary>
    public void SetFiles(string key, string[] extensions)
    {
        _files[key] = extensions;
    }

    /// <summary>The file types the text field with the key names, as <see cref="SetFiles"/> named them; false for any other field.</summary>
    public bool TryGetFiles(string key, out string[] extensions)
    {
        string[]? found;
        if (_files.TryGetValue(key, out found))
        {
            extensions = found;
            return true;
        }

        extensions = Array.Empty<string>();
        return false;
    }

    /// <summary>Names the lowest and highest a number field of the kind's rows takes, by the field's key; tools keep it within them.</summary>
    public void SetRange(string key, double minimum, double maximum)
    {
        double[] range = new double[] { minimum, maximum };
        _ranges[key] = range;
    }

    /// <summary>Names the lowest a number field takes, with no highest.</summary>
    public void SetMinimum(string key, double minimum)
    {
        SetRange(key, minimum, double.PositiveInfinity);
    }

    /// <summary>The range of the number field with the key, as <see cref="SetRange"/> named it; false for a field with none.</summary>
    public bool TryGetRange(string key, out double minimum, out double maximum)
    {
        double[]? range;
        if (_ranges.TryGetValue(key, out range))
        {
            minimum = range[0];
            maximum = range[1];
            return true;
        }

        minimum = double.NegativeInfinity;
        maximum = double.PositiveInfinity;
        return false;
    }

    /// <summary>The range of the number field with the key, written in UTF-8 as the rows' fields are read; nothing is allocated.</summary>
    public bool TryGetRange(ReadOnlySpan<byte> key, out double minimum, out double maximum)
    {
        minimum = double.NegativeInfinity;
        maximum = double.PositiveInfinity;
        if (_ranges.Count == 0 || key.Length > MaxKeyLength)
        {
            return false;
        }

        Span<char> name = stackalloc char[MaxKeyLength];
        int length = Encoding.UTF8.GetChars(key, name);
        Dictionary<string, double[]>.AlternateLookup<ReadOnlySpan<char>> lookup = _ranges.GetAlternateLookup<ReadOnlySpan<char>>();
        double[]? range;
        if (!lookup.TryGetValue(name.Slice(0, length), out range))
        {
            return false;
        }

        minimum = range[0];
        maximum = range[1];
        return true;
    }

    /// <summary>Names a number field of the kind's rows that takes whole numbers alone, by the field's key; tools keep it whole.</summary>
    public void SetWhole(string key)
    {
        _whole.Add(key);
    }

    /// <summary>Whether the number field with the key is a whole number, as <see cref="SetWhole"/> named it.</summary>
    public bool IsWhole(string key)
    {
        return _whole.Contains(key);
    }

    /// <summary>
    /// Names a kind whose rows can't share an entity with this one's, as a point light's and a spot light's; each names the other.
    /// The row read second is told and left out, and tools don't offer it.
    /// </summary>
    public void Exclude(string kind)
    {
        _excluded.Add(kind);
    }

    /// <summary>The kinds <see cref="Exclude"/> named.</summary>
    public IReadOnlyList<string> Excluded
    {
        get
        {
            return _excluded;
        }
    }

    /// <summary>Names a text field of the kind's rows that names an entity by its id, by the field's key; tools pick the entity.</summary>
    public void SetEntity(string key)
    {
        _entities.Add(key);
    }

    /// <summary>Whether the text field with the key names an entity, as <see cref="SetEntity"/> named it.</summary>
    public bool NamesEntity(string key)
    {
        return _entities.Contains(key);
    }

    /// <summary>Names a text field of the kind's rows that names a tag of the game, by the field's key; tools pick the tag.</summary>
    public void SetTag(string key)
    {
        _namedTags.Add(key);
    }

    /// <summary>Whether the text field with the key names a tag, as <see cref="SetTag"/> named it.</summary>
    public bool NamesTag(string key)
    {
        return _namedTags.Contains(key);
    }

    /// <summary>
    /// Every field a row takes, as JSON at the values the kind reads when the field is left out, so tools show them all and write
    /// only those changed.
    /// </summary>
    public void SetDefaults(string json)
    {
        _defaults = json;
    }

    /// <summary>The JSON of every field at its default, as <see cref="SetDefaults"/> named it; false for a kind that named none.</summary>
    public bool TryGetDefaults(out string json)
    {
        json = _defaults;
        return _defaults.Length > 0;
    }

    /// <summary>The JSON a new row starts from in tools, for a kind that refuses an empty object; the fields to fill.</summary>
    public void SetStart(string json)
    {
        _start = json;
    }

    /// <summary>The JSON a new row starts from, as <see cref="SetStart"/> named it; false when an empty object will do.</summary>
    public bool TryGetStart(out string json)
    {
        json = _start;
        return _start.Length > 0;
    }

    /// <summary>Whether saves keep this kind's rows; a kind whose rows never change while playing leaves it off.</summary>
    public virtual bool IsSaved
    {
        get
        {
            return false;
        }
    }

    /// <summary>
    /// A whole scene's rows of this kind at once: <paramref name="data"/>[i] is the row of <paramref name="entities"/>[i], and row
    /// i is what the <paramref name="context"/> answers about.
    /// </summary>
    public abstract void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context);

    /// <summary>One row as its scene file writes it, for the editor and for templates.</summary>
    public abstract void Write(Entity entity, Utf8JsonWriter writer);

    public abstract bool Has(Entity entity);

    public abstract void Remove(Entity entity);

    /// <summary>At the frame's end, the rows of every entity destroyed in it; entities without a row are skipped.</summary>
    public abstract void RemoveDestroyed(ReadOnlySpan<Entity> destroyed);

    /// <summary>Play began, or the entities were loaded or spawned while playing; each has a row of this kind.</summary>
    public virtual void Activate(ReadOnlySpan<Entity> entities)
    {
    }

    /// <summary>Play stopped; each entity has a row of this kind.</summary>
    public virtual void Deactivate(ReadOnlySpan<Entity> entities)
    {
    }

    /// <summary>The state worth keeping of the rows of these entities (a scene's), each after its entity's file id.</summary>
    public virtual void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
    }

    /// <summary>
    /// Lays what <see cref="Save"/> wrote over the rows of a scene loaded as authored, reading to the end of <paramref name="reader"/>;
    /// <paramref name="entities"/> are the scene's, for rows the save no longer had.
    /// </summary>
    public virtual void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
    }
}
