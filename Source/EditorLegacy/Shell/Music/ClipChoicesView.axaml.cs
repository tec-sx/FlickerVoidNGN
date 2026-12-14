using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

using FlickerVoid.EditorLegacy.Core.Music.Arrangements;

namespace FlickerVoid.EditorLegacy.Music;

/// <summary>The list a clip's triangle opens; a row plays its sound while the pointer is on it and a click swaps the clip to it.</summary>
public sealed partial class ClipChoicesView : UserControl
{
    public ClipChoicesView()
    {
        AvaloniaXamlLoader.Load(this);
        DetachedFromVisualTree += (_, _) => Audition?.Invoke(null);
    }

    /// <summary>Raised once a sound was picked, so the list closes.</summary>
    public event Action? Picked;

    /// <summary>Raised when the layer without a group asks for one, so the Layer tab is shown.</summary>
    public event Action? SetGroupRequested;

    /// <summary>Plays a sound file while the pointer is on its row, and stops for null.</summary>
    public Action<string?>? Audition { get; set; }

    private ClipChoicesViewModel? Choices => DataContext as ClipChoicesViewModel;

    private void HandleChoiceTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: ClipChoice choice } && Choices is { } choices)
        {
            Audition?.Invoke(null);
            choices.Pick(choice);
            Picked?.Invoke();
        }
    }

    private void HandleChoiceEntered(object? sender, PointerEventArgs e)
    {
        if (sender is Control { DataContext: ClipChoice choice })
        {
            Audition?.Invoke(choice.Path);
        }
    }

    private void HandleChoiceExited(object? sender, PointerEventArgs e) => Audition?.Invoke(null);

    private void HandleSetGroupClick(object? sender, RoutedEventArgs e) => SetGroupRequested?.Invoke();
}
