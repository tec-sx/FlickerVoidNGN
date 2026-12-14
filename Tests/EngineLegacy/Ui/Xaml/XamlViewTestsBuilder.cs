using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Ui.Xaml;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

/// <summary>
/// Builds a XAML view without a GPU, 960 by 540 unless asked otherwise, over a fake keyboard and mouse read by input actions: Navigate
/// (W A S D and the arrows, up positive) and Accept (Enter and Space), both listed by the Menu context. By default the view holds three
/// buttons 200 by 60 stacked at the top left (First, Second, Third) and counts their clicks; a frame reads the actions, then updates
/// the view. Noesis's warnings fail the test.
/// </summary>
internal sealed class XamlViewTestsBuilder : IDisposable
{
    public static readonly Tag Navigate = new("Input.Navigate");
    public static readonly Tag Accept = new("Input.Accept");
    public static readonly Tag Menu = new("Input.Context.Menu");

    public const string Buttons = """
        <StackPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    HorizontalAlignment="Left" VerticalAlignment="Top">
          <Button x:Name="First" Width="200" Height="60" Content="First" />
          <Button x:Name="Second" Width="200" Height="60" Content="Second" />
          <Button x:Name="Third" Width="200" Height="60" Content="Third" />
        </StackPanel>
        """;

    private const string Map = """
        {
          "type": "inputMap",
          "actions": [
            { "id": "Input.Navigate", "bindings": [
              { "key": "W", "value": [0, 1] }, { "key": "S", "value": [0, -1] }, { "key": "A", "value": [-1, 0] }, { "key": "D", "value": [1, 0] },
              { "key": "Up", "value": [0, 1] }, { "key": "Down", "value": [0, -1] }, { "key": "Left", "value": [-1, 0] }, { "key": "Right", "value": [1, 0] } ] },
            { "id": "Input.Accept", "bindings": [ { "key": "Enter" }, { "key": "Space" } ] }
          ],
          "contexts": [ { "id": "Input.Context.Menu", "actions": [ "Input.Navigate", "Input.Accept" ] } ]
        }
        """;

    private readonly Game _game = new(NullLoggerFactory.Instance);
    private readonly ProblemLogger _problems = new();
    private XamlView? _view;
    private string _xaml = Buttons;
    private int _width = 960;
    private int _height = 540;
    private bool _navigation;

    public XamlViewTestsBuilder()
    {
        NoesisRuntime.Start(_problems);
        _game.AddInput();
        JsonObject file = JsonNode.Parse(Map)!.AsObject();
        InputMap map = (InputMap)_game.Data.ReadAsset("Input.fvdata", file);
        Actions = new InputActions(Input, _game.Events, map);
    }

    public InputState Input { get; } = new();

    public InputActions Actions { get; }

    public XamlView View => _view ?? Build();

    /// <summary>The clicks on each button by name.</summary>
    public Dictionary<string, int> Clicks { get; } = [];

    /// <summary>The name of the element with the keyboard focus, or none.</summary>
    public string? Focused => (View.Content.Keyboard?.FocusedElement as Noesis.FrameworkElement)?.Name;

    public XamlViewTestsBuilder WithXaml(string xaml)
    {
        _xaml = xaml;
        return this;
    }

    public XamlViewTestsBuilder WithSize(int width, int height)
    {
        _width = width;
        _height = height;
        return this;
    }

    /// <summary>Moves the focus with Navigate and Accept in the Menu context.</summary>
    public XamlViewTestsBuilder WithNavigation()
    {
        _navigation = true;
        return this;
    }

    public T Find<T>(string name)
        where T : class => (T)View.Content.FindName(name);

    /// <summary>Runs one frame of the given length: the actions read the input, then the view takes it, and the input ends its frame.</summary>
    public void Frame(float seconds = 1f / 60)
    {
        XamlView view = View;
        GameTime time = new(TimeSpan.FromSeconds(seconds), TimeSpan.Zero, 1);
        Actions.Update(in time);
        _game.Events.Dispatch();
        view.Update(Input, seconds);
        Input.EndFrame();
    }

    public void Dispose()
    {
        _view?.Dispose();
        _game.Dispose();
        _problems.Messages.Should().BeEmpty("Noesis warned of nothing");
    }

    private XamlView Build()
    {
        Noesis.FrameworkElement content = (Noesis.FrameworkElement)Noesis.GUI.ParseXaml(_xaml);
        _view = new XamlView(content, _width, _height);
        if (_navigation)
        {
            XamlNavigation navigation = new(Actions, Navigate, Accept);
            navigation.Contexts.Add(Menu);
            _view.Navigation = navigation;
        }

        foreach (string name in new[] { "First", "Second", "Third" })
        {
            if (content.FindName(name) is Noesis.Button button)
            {
                Clicks[name] = 0;
                button.Click += (_, _) => Clicks[name]++;
            }
        }

        return _view;
    }

    /// <summary>Keeps Noesis's warnings and errors, but for its notice that it runs without a licence, which the first view of a run logs.</summary>
    private sealed class ProblemLogger : ILogger
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            string message = formatter(state, exception);
            if (IsEnabled(logLevel) && !message.Contains("[TRIAL]", StringComparison.Ordinal))
            {
                Messages.Add(message);
            }
        }
    }
}
