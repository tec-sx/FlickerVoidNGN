namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>Where a layer dragged by its header goes: its place among the layers, and the height the line marking it is drawn at.</summary>
public sealed record LayerDrop(int Target, double Line);
