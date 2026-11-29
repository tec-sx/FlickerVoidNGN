using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.Editor.Music;

/// <summary>Asks a yes or cancel question with what it touches; closing it cancels.</summary>
public sealed partial class ConfirmPrompt : Window
{
    public ConfirmPrompt()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public ConfirmPrompt(string question, string detail, string yes)
        : this()
    {
        this.FindControl<TextBlock>("Question")!.Text = question;
        this.FindControl<TextBlock>("Detail")!.Text = detail;
        this.FindControl<Button>("YesButton")!.Content = yes;
    }

    public static async Task<bool> Ask(Window owner, string question, string detail, string yes)
    {
        ConfirmPrompt prompt = new(question, detail, yes);
        bool? answer = await prompt.ShowDialog<bool?>(owner);
        return answer == true;
    }

    private void HandleYesClick(object? sender, RoutedEventArgs e) => Close(true);

    private void HandleCancelClick(object? sender, RoutedEventArgs e) => Close(false);
}
