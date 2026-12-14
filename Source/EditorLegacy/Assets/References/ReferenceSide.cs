namespace FlickerVoid.EditorLegacy.Assets.References;

/// <summary>Which side of the file in the middle a node stands on: what uses it to the left, what it uses to the right.</summary>
public enum ReferenceSide
{
    UsedBy = -1,
    Focus = 0,
    Uses = 1,
}
