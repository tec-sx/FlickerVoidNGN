namespace FlickerVoid.EditorLegacy.Assets.References;

/// <summary>
/// A wire from the card that names to the card it names, left to right, from a row when an open group's file names; one wire
/// however often a file names another, its label where it does (and how often), or the id it names a data asset by.
/// </summary>
public sealed class ReferenceLinkViewModel(ReferenceNodeViewModel from, int fromRow, ReferenceNodeViewModel to, int toRow, ContentLinkKind kind, string label)
{
    public ReferenceNodeViewModel From { get; } = from;

    public int FromRow { get; } = fromRow;

    public ReferenceNodeViewModel To { get; } = to;

    public int ToRow { get; } = toRow;

    public ContentLinkKind Kind { get; } = kind;

    /// <summary>Where the file is named, or empty when the wire reaches a group.</summary>
    public string Label { get; } = label;

    public double StartX => From.X + From.Width;

    public double StartY => From.GetPinY(FromRow);

    public double EndX => To.X;

    public double EndY => To.GetPinY(ToRow);

    public double LabelX => (StartX + EndX) / 2;

    public double LabelY => (StartY + EndY) / 2;

    public bool HasLabel => Label.Length > 0;

    public bool Touches(ReferenceNodeViewModel node) => From == node || To == node;
}
