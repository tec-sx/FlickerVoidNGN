using Avalonia.Media.Imaging;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Assets;

/// <summary>The current tile's preview, with an icon alone for a type that has no preview.</summary>
public sealed partial class AssetThumbnailViewModel : ObservableObject
{
    private readonly AssetThumbnails _cache;
    private string? _path;

    internal AssetThumbnailViewModel(AssetThumbnails cache)
    {
        _cache = cache;
    }

    [ObservableProperty]
    public partial Bitmap? Image { get; private set; }

    [ObservableProperty]
    public partial AssetType? Type { get; private set; }

    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    public partial bool HasFailed { get; private set; }

    internal bool InViewport { get; set; }

    internal void Bind(string? path, AssetType? type = null)
    {
        Type = type;
        if (_path == path)
        {
            return;
        }

        Image = null;
        if (_path != null)
        {
            _cache.Detach(_path, this);
        }

        _path = path;
        HasFailed = false;
        IsLoading = path != null;
        if (path != null)
        {
            _cache.Attach(path, this);
        }
    }

    internal void Show(Bitmap? image)
    {
        Image = image;
        IsLoading = false;
        HasFailed = image == null;
    }
}
