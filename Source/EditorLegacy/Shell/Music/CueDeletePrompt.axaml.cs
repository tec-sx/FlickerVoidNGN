using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

using FlickerVoid.EditorLegacy.Core.Music.Arrangements;

namespace FlickerVoid.EditorLegacy.Music;

/// <summary>Asks whether a cue's clips stay as bars that play once or go with it; closing it cancels.</summary>
public sealed partial class CueDeletePrompt : Window
{
    public CueDeletePrompt()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public CueDeletePrompt(string cue, int clips)
        : this()
    {
        TextBlock question = this.FindControl<TextBlock>("Question")!;
        string count = clips == 1 ? "1 clip" : $"{clips} clips";
        question.Text = $"{cue} holds {count}. Keep them as bars that play once, or remove them with the cue?";
    }

    public static async Task<CueDeleteChoice> Ask(Window owner, string cue, int clips)
    {
        CueDeletePrompt prompt = new(cue, clips);
        CueDeleteChoice? chosen = await prompt.ShowDialog<CueDeleteChoice?>(owner);
        return chosen ?? CueDeleteChoice.Cancel;
    }

    private void HandleKeepClick(object? sender, RoutedEventArgs e) => Close(CueDeleteChoice.KeepClips);

    private void HandleRemoveClick(object? sender, RoutedEventArgs e) => Close(CueDeleteChoice.RemoveClips);

    private void HandleCancelClick(object? sender, RoutedEventArgs e) => Close(null);
}
