namespace FlickerVoid.EditorLegacy.Assets;

/// <summary>A kind of file the content build takes from outside: its name, the type its files are and the extensions it reads.</summary>
public sealed record AssetImport(string Name, AssetType Type, IReadOnlyList<string> Extensions)
{
    /// <summary>The extensions as file patterns, for a file picker's filter (<c>*.glb</c>).</summary>
    public IReadOnlyList<string> Patterns => [.. Extensions.Select(static extension => "*" + extension)];
}
