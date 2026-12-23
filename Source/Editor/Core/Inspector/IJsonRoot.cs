using System.Text.Json.Nodes;

using Straylight.Editor.Core.Scenes;

namespace Straylight.Editor.Core.Inspector;

/// <summary>Where a JSON value's fields read and write: the whole object they sit in, such as a component on an entity or a flow's node.</summary>
public interface IJsonRoot
{
    /// <summary>The object as it is held now, or null where nothing is held.</summary>
    JsonNode? Read();

    /// <summary>Holds a whole new object in place of the old one.</summary>
    void Write(JsonNode? value);

    /// <summary>The words a text field with the key takes, such as a camera's projection; false for a free text.</summary>
    bool TryGetChoices(string key, out string[] words);

    /// <summary>The file types a text field with the key names a content file of, such as an animator's actor; false for any other.</summary>
    bool TryGetFiles(string key, out string[] extensions);

    /// <summary>
    /// Whether a text field with the key names an entity by its id, such as a camera cue's camera; <paramref name="rule"/> is the
    /// kind of the condition or effect the field sits in, or null for one of the object's own.
    /// </summary>
    bool NamesEntity(string? rule, string key);

    /// <summary>Whether a text field with the key names a tag, as <see cref="NamesEntity"/> asks of an entity.</summary>
    bool NamesTag(string? rule, string key);

    /// <summary>The scene whose entities a field naming one picks from, or null with none open.</summary>
    EditorScene? Scene { get; }

    /// <summary>The lowest and highest a number field with the key takes, such as a fog's density of 0 or more; false for a free number.</summary>
    bool TryGetRange(string key, out double minimum, out double maximum);
}
