using System.Text.Json.Serialization.Metadata;

using Straylight.Framework.Rules;

namespace Straylight.Editor.Assets.Data;

/// <summary>
/// A definition file being edited: the editor edits <see cref="Asset"/> in place, and <see cref="ContentDocument{T}.Hold"/> keeps its
/// values unsaved in the content until they are saved or discarded. Throws <see cref="InvalidDataException"/> when the game declares
/// no kind of that <c>type</c> or the file can't be read.
/// </summary>
public sealed class DataDocument : ContentDocument<object>
{
    public DataDocument(UnsavedContent content, DefinitionLibrary definitions, string path)
        : this(content, new DefinitionFormat(definitions, path), path)
    {
    }

    private DataDocument(UnsavedContent content, DefinitionFormat format, string path)
        : base(content, path, format.Read, format.Write)
    {
        TypeInfo = format.TypeInfo;
        Kind = format.Kind;
    }

    /// <summary>The kind's name, as the file's <c>type</c> gives it.</summary>
    public string Kind { get; }

    public object Asset
    {
        get
        {
            return Value;
        }
    }

    /// <summary>How the game reads the file's kind, which the form's fields follow.</summary>
    public JsonTypeInfo TypeInfo { get; }
}
