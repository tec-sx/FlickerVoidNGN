using System.Numerics;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Styles;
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
        Files.With("Themes/Theme.slstyle", """font Rajdhani 400 "Fonts/Rajdhani-Regular.ttf"; Text { font: Rajdhani; font-size: 20; }""");
        Library = new ViewLibrary(Files, new OutlineTable(), null, null);
        Screen = new ViewScreen(Library);
        Screen.Resize(new Vector2(1000, 500), 1);
        View = Screen.Show("Page.slview", model, 0);
        Screen.Update(0);
        return this;
    }

    /// <summary>Shows the page again with another model.</summary>
    public void Show(ViewModel model)
    {
        View = Screen.Show("Page.slview", model, 0);
        Screen.Update(0);
    }

    public void Update(float seconds = 0)
    {
        Screen.Update(seconds);
    }

    /// <summary>Brings the screen up to date picture by picture for a time.</summary>
    public void Play(float seconds)
    {
        for (float left = seconds; left > 0.0001f; left -= 0.02f)
        {
            Screen.Update(0.02f);
        }
    }

    /// <summary>The box on the target where an element was painted.</summary>
    public (Vector2 Least, Vector2 Most) Bounds(string id)
    {
        int node = Node(id);
        foreach (HitRow hit in Screen.Painter.Hits.AsSpan(0, Screen.Painter.HitCount))
        {
            if (hit.Element.Node == node)
            {
                Screen.Painter.GetBounds(hit, out Vector2 least, out Vector2 most);
                return (least, most);
            }
        }

        throw new InvalidOperationException("'" + id + "' stops no pointer.");
    }

    public bool IsPainted(string id) => Tree.IsPainted(Node(id));

    /// <summary>Drags from one point of the target to another.</summary>
    public void Drag(Vector2 from, Vector2 to)
    {
        Screen.MovePointer(from);
        Screen.PressPointer();
        Screen.MovePointer(to);
        Screen.Update(0);
        Screen.ReleasePointer();
        Screen.Update(0);
    }

    /// <summary>The middle of an element on the target.</summary>
    public Vector2 Middle(string id)
    {
        (Vector2 least, Vector2 most) = Bounds(id);
        return (least + most) * 0.5f;
    }

    /// <summary>Moves the pointer onto an element and brings the screen up to date.</summary>
    public void Point(string id)
    {
        Screen.MovePointer(Middle(id));
        Screen.Update(0);
    }

    public void Click(string id)
    {
        Point(id);
        Screen.PressPointer();
        Screen.ReleasePointer();
        Screen.Update(0);
    }

    /// <summary>Points somewhere with the keys and gives the id of what has the focus then.</summary>
    public string? Step(FocusDirectionType direction)
    {
        Screen.Step(direction);
        Screen.Update(0);
        return Focused;
    }

    /// <summary>The id of what is in focus.</summary>
    public string? Focused => Screen.Focus.Node == ElementTree.None ? null : Tree.Plans[Screen.Focus.Node].Id;

    public ElementStates States(string id) => Tree.States[Node(id)];

    public int Node(string id)
    {
        int node = Screen.Find(View, id);
        node.Should().NotBe(ElementTree.None, "the view has an element '{0}'. {1}", id, string.Join(" ", Library.Problems.Messages));
        return node;
    }

    public ref LayoutStyle Layout(string id) => ref Tree.Styles.Layouts[Tree.StyleOf[Node(id)]];

    public ref LookStyle Look(string id) => ref Tree.Styles.Looks[Tree.StyleOf[Node(id)]];

    /// <summary>How large the layout made an element.</summary>
    public Vector2 Size(string id) => Tree.Sizes[Node(id)];

    /// <summary>The words of a text.</summary>
    public string Text(string id)
    {
        var row = Tree.Texts.Rows[Tree.Rows[Node(id)]];
        return new string(row.Letters, 0, row.LetterCount);
    }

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
