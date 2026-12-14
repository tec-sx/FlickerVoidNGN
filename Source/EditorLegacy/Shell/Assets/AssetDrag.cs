using Avalonia.Input;

namespace FlickerVoid.EditorLegacy.Assets;

/// <summary>Content files and folders dragged out of the asset browser, within the editor: the viewport takes models, vehicles and buildings, and the browser's folders take anything to move it.</summary>
public static class AssetDrag
{
    private static readonly DataFormat<AssetEntry> Format = DataFormat.CreateInProcessFormat<AssetEntry>("FlickerVoid.Asset");

    public static Task<DragDropEffects> StartAsync(PointerPressedEventArgs pressed, AssetEntry asset)
    {
        DataTransfer transfer = new();
        DataTransferItem item = DataTransferItem.Create(Format, asset);
        transfer.Add(item);
        return DragDrop.DoDragDropAsync(pressed, transfer, DragDropEffects.Copy);
    }

    /// <summary>The file or folder being dragged, or null when the drag holds none.</summary>
    public static AssetEntry? GetEntry(IDataTransfer transfer)
    {
        return transfer.TryGetValue(Format);
    }

    /// <summary>The content path of the model, vehicle, building, prop, foliage or character being dragged, which the viewport places, or null when the drag holds none.</summary>
    public static string? GetPlaceable(IDataTransfer transfer)
    {
        AssetEntry? asset = transfer.TryGetValue(Format);
        if (asset is null || (asset.Type != AssetTypes.Model && asset.Type != AssetTypes.Vehicle && asset.Type != AssetTypes.Building && asset.Type != AssetTypes.Prop && asset.Type != AssetTypes.Foliage && asset.Type != AssetTypes.Character))
        {
            return null;
        }

        return asset.Path;
    }
}
