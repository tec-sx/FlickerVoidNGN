using System.Numerics;

using FlickerVoid.EngineLegacy.Runtime.Debugging;
using FlickerVoid.EngineLegacy.Ui.Xaml;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

/// <summary>Builds the interface's settings, registered in a console, and a view without a GPU laid out for 1920 by 1080 in a window that size.</summary>
internal sealed class UiSettingsTestsBuilder : IDisposable
{
    private XamlView? _view;

    public UiSettingsTestsBuilder()
    {
        NoesisRuntime.Start(NullLogger.Instance);
    }

    public DebugConsole Console { get; } = new();

    public XamlView View => _view ??= CreateView();

    public UiSettings Build()
    {
        UiSettings settings = new();
        settings.Register(Console);
        return settings;
    }

    public void Dispose() => _view?.Dispose();

    private static XamlView CreateView()
    {
        Noesis.Grid content = new();
        XamlView view = new(content, 1920, 1080) { LayoutSize = new Vector2(1920, 1080) };
        return view;
    }
}
