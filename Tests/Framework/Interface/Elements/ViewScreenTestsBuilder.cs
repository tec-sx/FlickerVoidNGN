using System.Numerics;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Tests.Templates;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Elements.Tests;

/// <summary>A screen that shows views written in a test, and what its elements are after an update.</summary>
internal sealed class ViewScreenTestsBuilder
{
    public MemoryFiles Files { get; } = new MemoryFiles();

    public ViewLibrary Library { get; private set; } = null!;

    public ViewScreen Screen { get; private set; } = null!;

    public View View { get; private set; } = null!;

    public ElementTree Tree => Screen.Tree;

    public ViewScreenTestsBuilder With(string path, string text)
    {
        Files.With(path, text);
        return this;
    }

    public ViewScreenTestsBuilder WithStyle(string style)
    {
        return With("Page.slstyle", style);
    }

    /// <summary>Shows a view on a screen of 1000 by 500 and brings it up to date.</summary>
    public ViewScreenTestsBuilder Build(string view, ViewModel? model = null)
    {
        Files.With("Page.slview", view);
        Files.With("Theme.slstyle", """font Rajdhani 400 "Fonts/Rajdhani-Regular.ttf"; Text { font: Rajdhani; font-size: 20; }""");
        Library = new ViewLibrary(Files, new OutlineTable(), null, null);
        Library.AddTheme("Theme.slstyle");
        Screen = new ViewScreen(Library);
        Screen.Resize(new Vector2(1000, 500), 1);
        View = Screen.Show("Page.slview", model, 0);
        Screen.Update(0);
        return this;
    }

    public void Update(float seconds = 0)
    {
        Screen.Update(seconds);
    }

    public int Node(string id)
    {
        int node = Screen.Find(View, id);
        node.Should().NotBe(ElementTree.None, "the view has an element '{0}'", id);
        return node;
    }

    public ref LayoutStyle Layout(string id) => ref Tree.Styles.Layouts[Tree.StyleOf[Node(id)]];

    public ref LookStyle Look(string id) => ref Tree.Styles.Looks[Tree.StyleOf[Node(id)]];

    /// <summary>The words of the texts that show, in the order written.</summary>
    public string[] Texts()
    {
        List<string> texts = new List<string>();
        int root = Tree.Blocks[View.Block].Start;
        for (int node = root; node != ElementTree.None; node = Tree.GetNextInside(node, root))
        {
            if (Tree.Plans[node].Type == Straylight.Framework.Elements.Templates.ElementType.Text && Tree.IsVisible(node))
            {
                var row = Tree.Texts.Rows[Tree.Rows[node]];
                texts.Add(new string(row.Letters, 0, row.LetterCount));
            }
        }

        return texts.ToArray();
    }
}
