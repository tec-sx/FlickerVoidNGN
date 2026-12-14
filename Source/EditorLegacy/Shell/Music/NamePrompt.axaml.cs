using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.EditorLegacy.Music;

/// <summary>Asks for a name; closing it, or an empty name, cancels.</summary>
public sealed partial class NamePrompt : Window
{
    private readonly TextBox _name;

    public NamePrompt()
    {
        AvaloniaXamlLoader.Load(this);
        _name = this.FindControl<TextBox>("NameBox")!;
        Opened += (_, _) =>
        {
            _name.Focus();
            _name.SelectAll();
        };
    }

    public NamePrompt(string question, string name)
        : this()
    {
        Title = question;
        this.FindControl<TextBlock>("Question")!.Text = question;
        _name.Text = name;
    }

    public static async Task<string?> Ask(Window owner, string question, string name)
    {
        NamePrompt prompt = new(question, name);
        return await prompt.ShowDialog<string?>(owner);
    }

    private void HandleOkClick(object? sender, RoutedEventArgs e)
    {
        string name = _name.Text?.Trim() ?? string.Empty;
        Close(name.Length > 0 ? name : null);
    }

    private void HandleCancelClick(object? sender, RoutedEventArgs e) => Close(null);
}
