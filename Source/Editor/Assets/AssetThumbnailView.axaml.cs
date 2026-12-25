using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;

using Straylight.Editor.Assets.References;

namespace Straylight.Editor.Assets;

/// <summary>A recycled drawer tile subscribes to its asset only while attached.</summary>
public sealed partial class AssetThumbnailView : UserControl
{
    private bool _attached;

    public AssetThumbnailView() : this(AssetThumbnails.Shared)
    {
    }

    internal AssetThumbnailView(AssetThumbnails cache)
    {
        Preview = new AssetThumbnailViewModel(cache);
        AvaloniaXamlLoader.Load(this);
        EffectiveViewportChanged += HandleViewport;
    }

    public AssetThumbnailViewModel Preview { get; }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        Bind();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        Preview.InViewport = false;
        Preview.Bind(null);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_attached)
        {
            Bind();
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_attached && change.Property == IsVisibleProperty)
        {
            Bind();
        }
    }

    private void Bind()
    {
        if (!IsVisible)
        {
            Preview.InViewport = false;
            Preview.Bind(null);
            return;
        }

        AssetEntry? entry = DataContext as AssetEntry;
        if (entry != null)
        {
            Preview.Bind(entry.Thumbnail, entry.Type);
            return;
        }

        ReferenceNodeViewModel? node = DataContext as ReferenceNodeViewModel;
        Preview.Bind(node?.Thumbnail, node?.Type);
    }

    private void HandleViewport(object? sender, EffectiveViewportChangedEventArgs e)
    {
        Rect tile = new Rect(Bounds.Size);
        Preview.InViewport = tile.Intersects(e.EffectiveViewport);
    }
}
