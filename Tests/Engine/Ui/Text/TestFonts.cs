using FlickerVoid.Engine.Ui.Text;

namespace FlickerVoid.Engine.Ui.Tests.Text;

/// <summary>The game's two fonts (SIL OFL 1.1, licences beside them), read from the tests' output folder.</summary>
internal static class TestFonts
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "Text", "Fonts");

    public static FontFace Rajdhani() => FontFace.FromFile(Path.Combine(Folder, "Rajdhani-Regular.ttf"));

    public static FontFace GlitchGoblin() => FontFace.FromFile(Path.Combine(Folder, "GlitchGoblin.ttf"));
}
