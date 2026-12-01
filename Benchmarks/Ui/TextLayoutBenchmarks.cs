using BenchmarkDotNet.Attributes;

using FlickerVoid.Engine.Ui.Text;

namespace FlickerVoid.Engine.Benchmarks.Ui;

/// <summary>
/// A label of the game's interface whose text changes every frame, as a distance or a count does, shaped and measured again; the
/// kit's work for a changed text before its glyphs are placed.
/// </summary>
[MemoryDiagnoser]
public class TextLayoutBenchmarks
{
    private static readonly string[] Texts = ["Distance 12 m", "Distance 13 m", "Distance 14 m"];

    private FontFace _face = null!;
    private TextLayout _layout = null!;
    private int _frame;

    [GlobalSetup]
    public void Setup()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Fonts", "Rajdhani-Regular.ttf");
        _face = FontFace.FromFile(path);
        _layout = new TextLayout(_face, 17) { MaxWidth = 300 };
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _layout.Dispose();
        _face.Dispose();
    }

    [Benchmark]
    public float Relayout()
    {
        _frame++;
        _layout.Text = Texts[_frame % Texts.Length];
        return _layout.Measure().X;
    }
}
