using System.Windows.Input;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;

namespace FlickerVoid.EditorLegacy.Controls;

/// <summary>
/// A tool that depends on something not made yet: while <see cref="IsMet"/> is false its content is shown dimmed and switched off
/// under a card naming what is missing, with a button that makes it when there is a <see cref="Command"/>.
/// </summary>
[PseudoClasses(UnmetClass)]
public class Prerequisite : ContentControl
{
    public static readonly StyledProperty<bool> IsMetProperty = AvaloniaProperty.Register<Prerequisite, bool>(nameof(IsMet), true);

    public static readonly StyledProperty<string?> MissingProperty = AvaloniaProperty.Register<Prerequisite, string?>(nameof(Missing));

    public static readonly StyledProperty<string?> ActionProperty = AvaloniaProperty.Register<Prerequisite, string?>(nameof(Action));

    public static readonly StyledProperty<ICommand?> CommandProperty = AvaloniaProperty.Register<Prerequisite, ICommand?>(nameof(Command));

    private const string UnmetClass = ":unmet";

    public Prerequisite()
    {
        UpdateClasses();
    }

    public bool IsMet
    {
        get => GetValue(IsMetProperty);
        set => SetValue(IsMetProperty, value);
    }

    /// <summary>What is missing, in a few words: <c>No limbs</c>.</summary>
    public string? Missing
    {
        get => GetValue(MissingProperty);
        set => SetValue(MissingProperty, value);
    }

    /// <summary>The button's text, such as <c>Add limb</c>; the button shows only with a <see cref="Command"/>.</summary>
    public string? Action
    {
        get => GetValue(ActionProperty);
        set => SetValue(ActionProperty, value);
    }

    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsMetProperty)
        {
            UpdateClasses();
        }
    }

    private void UpdateClasses() => PseudoClasses.Set(UnmetClass, !IsMet);
}
