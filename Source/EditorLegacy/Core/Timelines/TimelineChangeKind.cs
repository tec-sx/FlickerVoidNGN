namespace FlickerVoid.EditorLegacy.Core.Timelines;

/// <summary>What an edit on a timeline does.</summary>
public enum TimelineChangeKind
{
    MoveItem,
    ResizeItem,
    DeleteItem,

    /// <summary>Deletes the whole an item is part of, such as every repeat of a loop; the same as <see cref="DeleteItem"/> for an item that is whole.</summary>
    DeleteWhole,

    MoveRegion,
    ResizeRegion,
    CreateRegion,
    DeleteRegion,
}
