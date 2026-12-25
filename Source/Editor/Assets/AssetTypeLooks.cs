using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Straylight.Editor.Assets;

/// <summary>The icon and colour of each type of content file, as the asset browser shows them.</summary>
public static class AssetTypeLooks
{
    public static FuncValueConverter<AssetType, Geometry> Icon { get; } = new(GetIcon);

    public static FuncValueConverter<AssetType, IBrush> Brush { get; } = new(GetBrush);

    /// <summary>A folder's icon in the tree: the code root and its folders look like code.</summary>
    public static FuncValueConverter<AssetFolder, Geometry> FolderIcon { get; } = new(static folder => GetIcon(GetFolderType(folder)));

    public static FuncValueConverter<AssetFolder, IBrush> FolderBrush { get; } = new(static folder => GetBrush(GetFolderType(folder)));

    /// <summary>The icon of the file a content path names, by its extension, for fields that name files.</summary>
    public static FuncValueConverter<string?, Geometry> PathIcon { get; } = new(static path => GetIcon(AssetTypes.Find(path ?? "")));

    public static FuncValueConverter<string?, IBrush> PathBrush { get; } = new(static path => GetBrush(AssetTypes.Find(path ?? "")));

    /// <summary>A file's name is cut at its end; a tag, which no file type knows, at its start, as its last word tells it from the others.</summary>
    public static FuncValueConverter<string?, TextTrimming> PathTrimming { get; } = new(GetTrimming);

    /// <summary>Whether a tile is a folder's, drawn with a dashed frame.</summary>
    public static FuncValueConverter<AssetType?, bool> IsFolder { get; } = new(static type => type == AssetTypes.Folder);

    public static FuncValueConverter<AssetType?, bool> IsFile { get; } = new(static type => type != AssetTypes.Folder);

    /// <summary>Whether a tile is a sound's or an audio file's, which a second click plays.</summary>
    public static FuncValueConverter<AssetType?, bool> IsSound { get; } = new(static type => type == AssetTypes.Sound || type == AssetTypes.Audio);

    /// <summary>A brush of a colour written as <c>#RRGGBB</c>, such as a filter chip's; transparent for none.</summary>
    public static FuncValueConverter<string?, IBrush> HexBrush { get; } = new(GetHexBrush);

    private static TextTrimming GetTrimming(string? path)
    {
        AssetType type = AssetTypes.Find(path ?? string.Empty);
        if (type == AssetTypes.Other)
        {
            return TextTrimming.LeadingCharacterEllipsis;
        }

        return TextTrimming.CharacterEllipsis;
    }

    private static IBrush GetHexBrush(string? hex)
    {
        if (hex is null)
        {
            return Brushes.Transparent;
        }

        Color color = Color.Parse(hex);
        return new SolidColorBrush(color);
    }

    private static AssetType GetFolderType(AssetFolder? folder)
    {
        if (folder?.Path == AssetCatalog.CodePrefix)
        {
            return AssetTypes.Code;
        }

        return AssetTypes.Folder;
    }

    private static Geometry GetIcon(AssetType? type)
    {
        Geometry? icon = LucideIcons.Find(type?.Icon);
        return icon ?? LucideIcons.File;
    }

    private static IBrush GetBrush(AssetType? type)
    {
        AssetType shown = type ?? AssetTypes.Other;
        Color color = Color.Parse(shown.Color);
        return new SolidColorBrush(color);
    }
}
