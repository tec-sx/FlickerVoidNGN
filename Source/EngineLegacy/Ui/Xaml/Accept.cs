using System.Windows.Input;

namespace FlickerVoid.EngineLegacy.Ui.Xaml;

/// <summary>
/// Runs a command when a control in focus takes the accept key (the game's Accept action, as <see cref="XamlNavigation"/> sends it),
/// in place of what the control would do (<c>ui:Accept.Command="{Binding UseCommand}"</c>), so Enter can act on the item in focus
/// while a click only chooses it.
/// </summary>
public sealed class Accept : Noesis.DependencyObject
{
    public static readonly Noesis.DependencyProperty CommandProperty = Noesis.DependencyProperty.RegisterAttached(
        "Command",
        typeof(ICommand),
        typeof(Accept),
        new Noesis.PropertyMetadata(null, OnCommandChanged));

    public static ICommand? GetCommand(Noesis.DependencyObject element) => (ICommand?)element.GetValue(CommandProperty);

    public static void SetCommand(Noesis.DependencyObject element, ICommand? value) => element.SetValue(CommandProperty, value);

    private static void OnCommandChanged(Noesis.DependencyObject element, Noesis.DependencyPropertyChangedEventArgs change)
    {
        if (element is not Noesis.UIElement control)
        {
            return;
        }

        control.PreviewKeyDown -= HandleKeyDown;
        if (change.NewValue is not null)
        {
            control.PreviewKeyDown += HandleKeyDown;
        }
    }

    private static void HandleKeyDown(object sender, Noesis.KeyEventArgs e)
    {
        // Noesis hands controls the gamepad's accept as Space; the key sent is the original one.
        if (e.OriginalKey != Noesis.Key.GamepadAccept || sender is not Noesis.UIElement control || !control.IsKeyboardFocused)
        {
            return;
        }

        ICommand? command = GetCommand(control);
        if (command is null || !command.CanExecute(null))
        {
            return;
        }

        command.Execute(null);
        e.Handled = true;
    }
}
