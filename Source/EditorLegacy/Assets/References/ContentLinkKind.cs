namespace FlickerVoid.EditorLegacy.Assets.References;

/// <summary>How one file names another: by its path, by the id of the data asset, as text in code, or as a file a model keeps beside it.</summary>
public enum ContentLinkKind
{
    Path,
    Id,
    Code,
    Import,
}
