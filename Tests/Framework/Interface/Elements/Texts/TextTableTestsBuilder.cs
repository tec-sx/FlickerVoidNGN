using Straylight.Framework.Elements.Texts;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Fonts;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Elements.Tests.Texts;

/// <summary>A table of texts written in a font of the interface kit.</summary>
internal sealed class TextTableTestsBuilder
{
    private WordStyle _style = WordStyle.CreateRoot();

    public Font Font { get; } = new Font(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fonts", "Rajdhani-Regular.ttf")));

    public FontLibrary Fonts { get; } = new FontLibrary(new OutlineTable());

    public TextTable Table { get; private set; } = null!;

    public delegate void StyleChange(ref WordStyle style);

    public TextTableTestsBuilder With(StyleChange change)
    {
        change(ref _style);
        return this;
    }

    /// <summary>Makes the table with one text in it, its row 0.</summary>
    public TextTable Build(string words)
    {
        Fonts.Add("Rajdhani", 400, Font);
        Table = new TextTable(Fonts);
        _style.Family = "Rajdhani";
        _style.Size = 20;
        int row = Table.Add(0);
        Table.SetStyle(row, _style);
        Table.SetLetters(row, words);
        return Table;
    }

    /// <summary>The words of each line.</summary>
    public string[] Lines()
    {
        TextRow text = Table.Rows[0];
        return Enumerable.Range(0, text.LineCount).Select(i => new string(text.Letters, text.Lines[i].Start, text.Lines[i].Count)).ToArray();
    }

    /// <summary>How wide words are on one line.</summary>
    public float Width(string words)
    {
        float width = 0;
        for (int i = 0; i < words.Length; i++)
        {
            int glyph = Font.FindGlyph(words[i]);
            width += Font.GetAdvance(glyph);
            if (i > 0)
            {
                width += Font.GetKerning(Font.FindGlyph(words[i - 1]), glyph);
            }
        }

        return width * 20;
    }
}
