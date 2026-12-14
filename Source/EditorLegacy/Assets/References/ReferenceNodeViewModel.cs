using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Core.Flows;

namespace FlickerVoid.EditorLegacy.Assets.References;

/// <summary>
/// A card on the references canvas: a file (the one in the middle, one that uses it or one it uses), or a group of the files of one
/// category in a column that holds too many to show apart, open as rows or folded to the kinds it holds.
/// </summary>
public sealed partial class ReferenceNodeViewModel : ObservableObject
{
    public const double FileWidth = 230;
    public const double WideWidth = 250;
    public const double HeaderHeight = 26;
    public const double LineHeight = 18;
    public const double RowHeight = 22;
    public const double PreviewHeight = 64;

    /// <summary>The room above and below a file card's lines.</summary>
    private const double BodyPadding = 13;

    /// <summary>The width a folded group's chips wrap in, and what each chip takes besides its text.</summary>
    private const double ChipsWidth = WideWidth - 16;
    private const double ChipPadding = 34;
    private const double ChipCharacter = 6.3;
    private const double ChipGap = 4;

    /// <summary>A file's card.</summary>
    public ReferenceNodeViewModel(string key, string path, string name, AssetType type, string kind, string folder, string line, ReferenceSide side, int column)
    {
        Key = key;
        Path = path;
        Name = name;
        Type = type;
        Kind = kind;
        Folder = folder;
        Line = line;
        Side = side;
        Column = column;
        Width = side == ReferenceSide.Focus ? WideWidth : FileWidth;
        Rows = [];
        Chips = [];
    }

    /// <summary>A group's card.</summary>
    public ReferenceNodeViewModel(string key, AssetType type, string category, IReadOnlyList<ReferenceRowViewModel> rows, IReadOnlyList<ReferenceChip> chips,
        bool isExpanded, ReferenceSide side, int column)
    {
        Key = key;
        Path = null;
        Name = category;
        Type = type;
        Kind = $"{rows.Count}";
        Folder = "";
        Line = "";
        Side = side;
        Column = column;
        Width = WideWidth;
        Rows = rows;
        Chips = chips;
        IsGroup = true;
        IsExpanded = isExpanded;
    }

    /// <summary>What keeps it the same card as the graph is drawn again: its side, column and file or category.</summary>
    public string Key { get; }

    /// <summary>The file, or null for a group.</summary>
    public string? Path { get; }

    public string Name { get; }

    public AssetType Type { get; }

    /// <summary>What the header says on the right: the kind of file (a data asset's type) or a group's count.</summary>
    public string Kind { get; }

    public string Folder { get; }

    /// <summary>The card's second line: a data asset's id, else how many files use it and it uses.</summary>
    public string Line { get; }

    public ReferenceSide Side { get; }

    /// <summary>Steps from the middle: negative for what uses it.</summary>
    public int Column { get; }

    public bool IsFocus => Side == ReferenceSide.Focus;

    public bool IsGroup { get; }

    public bool IsExpanded { get; }

    /// <summary>Whether the file is named but the project lacks it.</summary>
    public bool IsMissing { get; init; }

    public IReadOnlyList<ReferenceRowViewModel> Rows { get; }

    public IReadOnlyList<ReferenceChip> Chips { get; }

    public bool ShowsRows => IsGroup && IsExpanded;

    public bool ShowsChips => IsGroup && !IsExpanded;

    public bool HasFolder => Folder.Length > 0;

    /// <summary>The side the card stands on, as the side column's list of files says it.</summary>
    public string SideText => Side switch
    {
        ReferenceSide.UsedBy => "Used by",
        ReferenceSide.Uses => "Uses",
        _ => "",
    };

    public bool HasLine => Line.Length > 0;

    /// <summary>The image the card in the middle shows of its file, by full path; null for none.</summary>
    public string? Thumbnail { get; init; }

    /// <summary>The boxes of a flow's nodes the card in the middle shows, fitted to its preview; empty for none.</summary>
    public IReadOnlyList<CanvasBox> PreviewBoxes { get; init; } = [];

    public bool HasPreview => Thumbnail is not null || PreviewBoxes.Count > 0 || IsFocus;

    public bool HasOutline => PreviewBoxes.Count > 0;

    /// <summary>Whether the preview shows the type's icon, having no picture or outline of the file.</summary>
    public bool ShowsTypeIcon => Thumbnail is null && PreviewBoxes.Count == 0;

    public double Width { get; }

    public double Height
    {
        get
        {
            if (IsGroup)
            {
                return IsExpanded ? HeaderHeight + 4 + (Rows.Count * RowHeight) : HeaderHeight + 10 + (CountChipRows() * RowHeight);
            }

            int lines = (HasFolder ? 1 : 0) + (HasLine ? 1 : 0);
            double height = HeaderHeight + BodyPadding + (lines * LineHeight);
            if (HasPreview)
            {
                height += PreviewHeight + 6;
            }

            return height;
        }
    }

    [ObservableProperty]
    public partial double X { get; set; }

    [ObservableProperty]
    public partial double Y { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Where wires leave or reach the card: the middle of its header, or of a row of an open group.</summary>
    public double GetPinY(int row)
    {
        if (row < 0 || !ShowsRows)
        {
            return Y + (HeaderHeight / 2);
        }

        return Y + HeaderHeight + 2 + (row * RowHeight) + (RowHeight / 2);
    }

    public int FindRow(string path)
    {
        for (int index = 0; index < Rows.Count; index++)
        {
            if (Rows[index].Path == path)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>How many rows a folded group's chips wrap into.</summary>
    private int CountChipRows()
    {
        int rows = 1;
        double used = 0;
        foreach (ReferenceChip chip in Chips)
        {
            double width = ChipPadding + (chip.Text.Length * ChipCharacter);
            if (used > 0 && used + ChipGap + width > ChipsWidth)
            {
                rows++;
                used = 0;
            }

            used += (used > 0 ? ChipGap : 0) + width;
        }

        return rows;
    }
}
