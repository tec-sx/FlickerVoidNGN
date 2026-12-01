using FlickerVoid.Engine.Ui.Text;

namespace FlickerVoid.Engine.Ui.Tests.Text;

/// <summary>Builds text layouts in the game's text font, Rajdhani, at its HUD size of 17.</summary>
internal sealed class TextLayoutTestsBuilder : IDisposable
{
    private readonly List<TextLayout> _layouts = [];

    public FontFace Face { get; } = TestFonts.Rajdhani();

    public TextLayout Layout(string text, float size = 17)
    {
        TextLayout layout = new(Face, size) { Text = text };
        _layouts.Add(layout);
        return layout;
    }

    public void Dispose()
    {
        foreach (TextLayout layout in _layouts)
        {
            layout.Dispose();
        }

        Face.Dispose();
    }
}
