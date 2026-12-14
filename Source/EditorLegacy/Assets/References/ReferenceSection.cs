using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Assets.References;

/// <summary>The files of one kind in a group, as a card of the side column: folded, it says how many and the first.</summary>
public sealed partial class ReferenceSection(AssetType type, string title, IReadOnlyList<ReferenceEntry> entries) : ObservableObject
{
    public AssetType Type { get; } = type;

    public string Title { get; } = title;

    public IReadOnlyList<ReferenceEntry> Entries { get; } = entries;

    /// <summary>What the folded card says: the count, and the one file when there is one.</summary>
    public string Note => Entries.Count == 1 ? $"1 · {Entries[0].Name}" : $"{Entries.Count}";

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = entries.Count > 1;
}
