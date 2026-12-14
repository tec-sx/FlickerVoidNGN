namespace FlickerVoid.EditorLegacy.Assets.References;

/// <summary>A row of the side column: a file, where it names or is named, and its folder.</summary>
public sealed record ReferenceEntry(string Path, string Name, AssetType Type, string Where, string Folder);
