namespace FlickerVoid.EditorLegacy.Assets.References;

/// <summary>A file in an open group node: its name and folder on one row, with pins at both ends.</summary>
public sealed class ReferenceRowViewModel(string path, string name, AssetType type, string folder)
{
    public string Path { get; } = path;

    public string Name { get; } = name;

    public AssetType Type { get; } = type;

    public string Folder { get; } = folder;
}
