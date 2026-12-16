using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Tools.Builder.Formats;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Editor.Assets.Clips;

/// <summary>
/// The side-by-side view of the Compression tab (board 7): the character on the left played with one preset (the source at first)
/// and beside it with another (the chosen one), the right's error per joint as heat, the source's skeleton as a ghost over it, and
/// its errors drawn larger by <see cref="Exaggerate"/>.
/// </summary>
public sealed partial class ClipCompareViewModel : ObservableObject
{
    /// <summary>How many times larger Exaggerate can draw the errors.</summary>
    public static IReadOnlyList<int> Exaggerations { get; } = [1, 5, 10, 20, 50];

    /// <summary>The heat legend's top: the tolerance the heat is red from.</summary>
    public static string AllowedText { get; } = ClipCompressionViewModel.FormatMillimetres(ClipCompressionViewModel.Allowed);

    private readonly ClipCompressionViewModel _compression;

    public ClipCompareViewModel(ClipCompressionViewModel compression)
    {
        _compression = compression;
    }

    /// <summary>Whether the viewport shows the two sides.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LeftClip), nameof(LeftLabel))]
    public partial ClipPresetRow? Left { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RightClip), nameof(RightLabel))]
    public partial ClipPresetRow? Right { get; set; }

    /// <summary>Whether the right's joints are tinted by their error, green to red at the tolerance.</summary>
    [ObservableProperty]
    public partial bool ShowsHeat { get; set; } = true;

    /// <summary>Whether the left's skeleton is drawn faintly over the right's.</summary>
    [ObservableProperty]
    public partial bool ShowsGhost { get; set; }

    /// <summary>How many times larger the right's skeleton draws its joints' errors.</summary>
    [ObservableProperty]
    public partial int Exaggerate { get; set; } = 20;

    /// <summary>The left's clip as compressed, or null for the source, which plays the model's own take.</summary>
    public Clip? LeftClip => FindClip(Left);

    public Clip? RightClip => FindClip(Right);

    /// <summary>What the left shows over the viewport: "Source · 212 KB · 54 frames", or a preset's size and ratio.</summary>
    public string LeftLabel => MakeLabel(Left);

    public string RightLabel => MakeLabel(Right);

    /// <summary>The right's error at each joint, in metres, at the source's frame nearest the time; none for the source.</summary>
    public IReadOnlyDictionary<string, float> ErrorsAt(double time)
    {
        Dictionary<string, float> errors = new(StringComparer.Ordinal);
        if (Right is null || _compression.FindMeasure(Right.Preset) is not { } measure)
        {
            return errors;
        }

        int frame = (int)Math.Round(time * _compression.FrameRate);
        foreach ((string joint, float[] frames) in measure.JointErrors)
        {
            int clamped = Math.Clamp(frame, 0, frames.Length - 1);
            errors[joint] = frames[clamped];
        }

        return errors;
    }

    /// <summary>Finds both sides again among the dock's rows after it measured again, the source and the chosen preset at first.</summary>
    internal void Refresh()
    {
        IReadOnlyList<ClipPresetRow> rows = _compression.Rows;
        string? left = Left?.Preset;
        string? right = Right?.Preset;
        Left = rows.FirstOrDefault(row => row.Preset == left) ?? rows.FirstOrDefault(static row => row.IsSource);
        Right = rows.FirstOrDefault(row => row.Preset == right) ?? _compression.Selected;
        OnPropertyChanged(nameof(LeftClip));
        OnPropertyChanged(nameof(RightClip));
        OnPropertyChanged(nameof(LeftLabel));
        OnPropertyChanged(nameof(RightLabel));
    }

    private Clip? FindClip(ClipPresetRow? row)
    {
        if (row is null || row.IsSource)
        {
            return null;
        }

        return _compression.FindMeasure(row.Preset)?.Clip;
    }

    private string MakeLabel(ClipPresetRow? row)
    {
        if (row is null)
        {
            return "";
        }

        if (row.IsSource)
        {
            int frames = (int)Math.Round(_compression.Duration * _compression.FrameRate) + 1;
            return string.Create(CultureInfo.InvariantCulture, $"{row.Name} · {row.Size} · {frames} frames");
        }

        return $"{row.Name} · {row.Size} · {row.Ratio}";
    }
}
