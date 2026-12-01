using System.Numerics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Themes.Fluent;

using BenchmarkDotNet.Attributes;

using FlickerVoid.Engine.Platform.Input;
using FlickerVoid.Engine.Ui.Surfaces;

namespace FlickerVoid.Engine.Benchmarks.Ui;

/// <summary>
/// A frame of the game's interface at 1080p, as the game loop runs it: the mouse moves, a key is typed and a small part turns, as
/// the minimap does while the player walks, then the controls are handed the input and drawn.
/// </summary>
[MemoryDiagnoser]
public class UiSurfaceBenchmarks
{
    private const int Width = 1920;
    private const int Height = 1080;

    private readonly InputState _input = new();
    private readonly RotateTransform _turn = new();
    private UiSurface _surface = null!;
    private int _frame;

    [GlobalSetup]
    public void Setup()
    {
        UiPlatform.Start<FluentApplication>();
        Border needle = new() { Width = 8, Height = 120, Background = Brushes.White, RenderTransform = _turn };
        Border map = new()
        {
            Width = 170,
            Height = 170,
            Background = Brushes.Navy,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Child = needle,
        };
        Button next = new()
        {
            Content = "Next",
            Width = 160,
            Height = 40,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        Grid root = new() { Children = { map, next } };
        _surface = new UiSurface(root, Width, Height);
    }

    [GlobalCleanup]
    public void Cleanup() => _surface.Dispose();

    [Benchmark]
    public bool Frame()
    {
        _frame++;
        _turn.Angle = _frame % 360;
        Vector2 pointer = new(400 + (_frame % 200), 300);
        _input.MoveMouse(pointer);
        _input.TypeText('w');
        _surface.Update(_input);
        _input.EndFrame();
        return _surface.Draw();
    }

    /// <summary>An application with the Fluent theme, which gives the surface's root and the button their templates.</summary>
    private sealed class FluentApplication : Application
    {
        public override void Initialize() => Styles.Add(new FluentTheme());
    }
}
