namespace FlickerVoid.EditorLegacy.Assets;

/// <summary>
/// A content file or folder: its path in the content folder with forward slashes, its name without extensions, and its type. A file
/// with the files it owns and its settings (<see cref="AssetCatalog"/>) is a group, which renames, moves, duplicates and deletes as
/// one.
/// </summary>
public sealed record AssetEntry(string Path, string Name, AssetType Type)
{
    /// <summary>The files named after this one, which go with it.</summary>
    public IReadOnlyList<AssetEntry> Owned { get; init; } = [];

    /// <summary>
    /// The settings files named after this one (Paper.png.fvtexture, Fox.glb.fvimport), which go with it but the browser never
    /// lists, as only this file's own editor changes them.
    /// </summary>
    public IReadOnlyList<AssetEntry> Settings { get; init; } = [];

    /// <summary>Every file of the group this one heads: itself, the files it owns, then its settings.</summary>
    public List<AssetEntry> GroupFiles => [this, .. Owned, .. Settings];

    /// <summary>The path of the file that owns this one; null when none does.</summary>
    public string? Owner { get; init; }

    /// <summary>The full path of the image its tile shows in place of its type's icon; null when it is not an image the browser draws.</summary>
    public string? Thumbnail { get; init; }

    /// <summary>Whether the browser lists the owned files after this one; left out of equality, so expanding keeps the selection.</summary>
    public bool IsExpanded { get; init; }

    /// <summary>Whether the file is a model the open import popup is importing, so its tile is marked; left out of equality.</summary>
    public bool IsImporting { get; init; }

    /// <summary>Whether the file owns files or is owned, so its tile is framed.</summary>
    public bool IsGrouped => Owned.Count > 0 || Owner is not null;

    /// <summary>What the tile shows: the name, or an owned file's whole file name, as the files of a group share their name.</summary>
    public string Label => Owner is null ? Name : Path[(Path.LastIndexOf('/') + 1)..];

    public bool Equals(AssetEntry? other)
    {
        return other is not null && Path == other.Path && Name == other.Name && Type == other.Type && Owner == other.Owner
            && Owned.SequenceEqual(other.Owned) && Settings.SequenceEqual(other.Settings);
    }

    public override int GetHashCode() => HashCode.Combine(Path, Name, Type, Owner);
}
