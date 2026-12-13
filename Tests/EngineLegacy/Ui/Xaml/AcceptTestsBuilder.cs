using System.Windows.Input;

using FlickerVoid.EngineLegacy.Ui.Xaml;

using Silk.NET.Input;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

/// <summary>
/// Builds a view of two radio buttons (First and Second) whose accept runs a command that counts its runs, over the input actions of
/// <see cref="XamlViewTestsBuilder"/>, in the Menu context.
/// </summary>
internal sealed class AcceptTestsBuilder : IDisposable
{
    private const string Xaml = """
        <StackPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    xmlns:ui="clr-namespace:FlickerVoid.EngineLegacy.Ui.Xaml;assembly=FlickerVoid.EngineLegacy.Ui"
                    HorizontalAlignment="Left" VerticalAlignment="Top">
          <RadioButton x:Name="First" Width="200" Height="60" Content="First" ui:Accept.Command="{Binding Act}" />
          <RadioButton x:Name="Second" Width="200" Height="60" Content="Second" ui:Accept.Command="{Binding Act}" />
        </StackPanel>
        """;

    private readonly XamlViewTestsBuilder _view = new XamlViewTestsBuilder().WithXaml(Xaml).WithNavigation();
    private readonly CountingCommand _command = new();

    public AcceptTestsBuilder()
    {
        _view.View.Content.DataContext = new Model(_command);
        _view.Actions.Enter(XamlViewTestsBuilder.Menu);
        _view.Frame();
    }

    /// <summary>How many times the command ran.</summary>
    public int Runs => _command.Runs;

    public Noesis.RadioButton First => _view.Find<Noesis.RadioButton>("First");

    public Noesis.RadioButton Second => _view.Find<Noesis.RadioButton>("Second");

    public void PressEnter()
    {
        _view.Input.PressKey(Key.Enter);
        _view.Frame();
        _view.Input.ReleaseKey(Key.Enter);
        _view.Frame();
    }

    public void Click(Noesis.FrameworkElement element)
    {
        Noesis.Point centre = element.PointToScreen(new Noesis.Point(element.ActualWidth / 2, element.ActualHeight / 2));
        _view.Input.MoveMouse(new System.Numerics.Vector2(centre.X, centre.Y));
        _view.Frame();
        _view.Input.PressButton(MouseButton.Left);
        _view.Frame();
        _view.Input.ReleaseButton(MouseButton.Left);
        _view.Frame();
    }

    public void Dispose() => _view.Dispose();

    /// <summary>The view's data context: the command its buttons accept with.</summary>
    public sealed class Model(ICommand act)
    {
        public ICommand Act { get; } = act;
    }

    private sealed class CountingCommand : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public int Runs { get; private set; }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => Runs++;
    }
}
