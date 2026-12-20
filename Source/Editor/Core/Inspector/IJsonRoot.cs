using System.Text.Json.Nodes;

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

    /// <summary>The lowest and highest a number field with the key takes, such as a fog's density of 0 or more; false for a free number.</summary>
    bool TryGetRange(string key, out double minimum, out double maximum);
}
