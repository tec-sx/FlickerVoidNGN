using Avalonia.Data.Converters;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Assets;

namespace FlickerVoid.EditorLegacy.References;

/// <summary>The tinted headers of the references' cards: each file type's colour, faint, as the flow graph tints its nodes.</summary>
public static class ReferenceLooks
{
    /// <summary>How strongly a header shows its type's colour, out of 255.</summary>
    private const byte TintAlpha = 0x30;

    public static FuncValueConverter<AssetType?, IBrush> Header { get; } = new(GetHeader);

    private static IBrush GetHeader(AssetType? type)
    {
        AssetType shown = type ?? AssetTypes.Other;
        Color color = Color.Parse(shown.Color);
        Color tint = Color.FromArgb(TintAlpha, color.R, color.G, color.B);
        return new SolidColorBrush(tint);
    }
}
