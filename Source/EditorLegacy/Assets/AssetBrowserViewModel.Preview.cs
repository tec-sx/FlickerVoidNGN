using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EngineLegacy.Audio.Sounds;

namespace FlickerVoid.EditorLegacy.Assets;

/// <summary>
/// Listening to a sound in the browser: a click on the selected sound or audio file plays it once, after the double-click time has
/// passed without a second click (which opens it instead), and another click stops it.
/// </summary>
public sealed partial class AssetBrowserViewModel
{
    private SoundHandle _preview;
    private TimeSpan? _clickDue;

    /// <summary>What the browser plays sounds through, made when first asked for; none plays nothing.</summary>
    public Func<ISoundPreview?>? Sounds { get; set; }

    /// <summary>Whether the selected file is a sound or an audio file the browser can play.</summary>
    public bool CanPreview => SelectedAsset?.Type is { } type && (type == AssetTypes.Sound || type == AssetTypes.Audio);

    /// <summary>Whether the selected sound plays.</summary>
    [ObservableProperty]
    public partial bool IsPreviewPlaying { get; private set; }

    /// <summary>Plays the selected sound once, or stops it while it plays.</summary>
    public void TogglePreview()
    {
        if (IsPreviewPlaying)
        {
            StopPreview();
            return;
        }

        if (!CanPreview || Sounds?.Invoke() is not { } sounds || SelectedAsset is not { } asset)
        {
            return;
        }

        SoundHandle handle = sounds.PlayOnce(asset.Path);
        _preview = handle;
        IsPreviewPlaying = !handle.IsNone;
    }

    /// <summary>A click on the selected file at a time: it plays or stops the sound once a double-click can no longer follow.</summary>
    public void ClickSelected(TimeSpan now, TimeSpan doubleClick)
    {
        if (CanPreview)
        {
            _clickDue = now + doubleClick;
        }
    }

    /// <summary>Forgets the click waiting to play, as a double-click opens the file instead.</summary>
    public void CancelClick() => _clickDue = null;

    /// <summary>Plays the click that waited long enough and notices a sound's end; whether a click still waits or a sound plays.</summary>
    public bool FollowPreview(TimeSpan now)
    {
        if (_clickDue is { } due && now >= due)
        {
            _clickDue = null;
            TogglePreview();
        }

        if (IsPreviewPlaying && Sounds?.Invoke()?.IsPlaying(_preview) != true)
        {
            _preview = SoundHandle.None;
            IsPreviewPlaying = false;
        }

        return _clickDue is not null || IsPreviewPlaying;
    }

    private void StopPreview()
    {
        _clickDue = null;
        if (!IsPreviewPlaying)
        {
            return;
        }

        Sounds?.Invoke()?.Stop(_preview);
        _preview = SoundHandle.None;
        IsPreviewPlaying = false;
    }

    partial void OnSelectedAssetChanged(AssetEntry? value)
    {
        StopPreview();
        OnPropertyChanged(nameof(CanPreview));
        FollowSelectionInImport(value);
    }
}
