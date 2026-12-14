namespace FlickerVoid.EditorLegacy.Assets.References;

/// <summary>A kind of file a folded group holds, and how many (<c>Material 12</c>).</summary>
public sealed record ReferenceChip(AssetType Type, string Label, int Count)
{
    public string Text => $"{Label} {Count}";
}
