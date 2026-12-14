using BenchmarkDotNet.Attributes;

using Microsoft.Extensions.Logging.Abstractions;

using FlickerVoid.EngineLegacy.Ui.Xaml;

namespace FlickerVoid.EngineLegacy.Benchmarks.Ui;

/// <summary>
/// The CPU side of a frame of the game's interface on Noesis at 1080p, the same controls the Avalonia interface was timed with (82 µs a frame): the
/// mouse moves, a key is typed and the needle turns, then the view handles the input and lays out. Drawing happens on the GPU.
/// </summary>
[MemoryDiagnoser]
public class XamlViewBenchmarks
{
    private const string Xaml = """
        <Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <Border Width="170" Height="170" Background="Navy" HorizontalAlignment="Right" VerticalAlignment="Bottom">
            <Border Width="8" Height="120" Background="White" RenderTransformOrigin="0.5,0.5">
              <Border.RenderTransform>
                <RotateTransform x:Name="Turn" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" />
              </Border.RenderTransform>
            </Border>
          </Border>
          <Button Content="Next" Width="160" Height="40" HorizontalAlignment="Center" VerticalAlignment="Bottom" />
        </Grid>
        """;

    private Noesis.View _view = null!;
    private Noesis.RotateTransform _turn = null!;
    private int _frame;

    [GlobalSetup]
    public void Setup()
    {
        NoesisRuntime.Start(NullLogger.Instance);
        Noesis.Grid root = (Noesis.Grid)Noesis.GUI.ParseXaml(Xaml);
        _turn = (Noesis.RotateTransform)root.FindName("Turn");
        _view = Noesis.GUI.CreateView(root);
        _view.SetSize(1920, 1080);
        _view.Activate();
        _view.Update(0);
    }

    [Benchmark]
    public bool Frame()
    {
        _frame++;
        _turn.Angle = _frame % 360;
        _view.MouseMove(400 + (_frame % 200), 300);
        _view.Char('w');
        return _view.Update(_frame / 60.0);
    }
}
