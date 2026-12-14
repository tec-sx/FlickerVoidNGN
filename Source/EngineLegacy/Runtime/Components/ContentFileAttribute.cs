namespace FlickerVoid.EngineLegacy.Runtime.Components;

/// <summary>
/// Marks a string property (or each string of a list) as a file in the content folder with one of the extensions, so the editor
/// suggests those files and the content check reports others; with <see cref="DataType"/>, a <c>.fvdata</c> file must hold that type.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ContentFileAttribute(params string[] extensions) : Attribute
{
    public IReadOnlyList<string> Extensions { get; } = extensions;

    /// <summary>The data asset type a <c>.fvdata</c> file named must hold (its <c>type</c>, such as <c>item</c>); null for any.</summary>
    public string? DataType { get; init; }

    /// <summary>The kind of file the editor offers, as its content drawer names it (<c>Music</c> or <c>Ambience</c>); null for any.</summary>
    public string? Kind { get; init; }
}
