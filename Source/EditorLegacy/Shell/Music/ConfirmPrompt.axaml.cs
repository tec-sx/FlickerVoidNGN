using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.EditorLegacy.Music;

/// <summary>Asks a yes or no question with what it touches; closing it answers no.</summary>
public sealed partial class ConfirmPrompt : Window
{
    public ConfirmPrompt()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public ConfirmPrompt(string question, string detail, string yes, string no)
        : this()
    {
        this.FindControl<Button>("NoButton")!.Content = no;
        this.FindControl<TextBlock>("Question")!.Text = question;
        this.FindControl<TextBlock>("Detail")!.Text = detail;
        this.FindControl<Button>("YesButton")!.Content = yes;
    }

    public static async Task<bool> Ask(Window owner, string question, string detail, string yes, string no = "Cancel")
    {
        ConfirmPrompt prompt = new(question, detail, yes, no);
        bool? answer = await prompt.ShowDialog<bool?>(owner);
        return answer == true;
    }

    private void HandleYesClick(object? sender, RoutedEventArgs e) => Close(true);

    private void HandleCancelClick(object? sender, RoutedEventArgs e) => Close(false);
}
