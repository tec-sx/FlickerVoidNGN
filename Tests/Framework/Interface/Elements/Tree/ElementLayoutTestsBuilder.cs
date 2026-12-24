using System.Numerics;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Tests.Templates;
using Straylight.Framework.Elements.Texts;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Elements.Tests.Tree;

/// <summary>Lays out a view written in a test and tells where its elements lie, counted in the order written.</summary>
internal sealed class ElementLayoutTestsBuilder
{
    private readonly MemoryFiles _files = new MemoryFiles();
    private Vector2 _size = new Vector2(1000, 500);

    public ElementTree Tree { get; private set; } = null!;

    public ElementLayout Layout { get; private set; } = null!;

    public ElementLayoutTestsBuilder WithStyle(string style)
    {
        _files.With("Page.slstyle", style);
        return this;
    }

    public ElementLayoutTestsBuilder WithSize(float width, float height)
    {
        _size = new Vector2(width, height);
        return this;
    }

    public ElementLayoutTestsBuilder Build(string view)
    {
        _files.With("Page.slview", view);
        ViewTemplate template = TemplateBuilder.Build(_files, "Page.slview");
        StyleTable styles = new StyleTable();
        TextTable texts = new TextTable(new FontLibrary(new OutlineTable()));
        Tree = new ElementTree(styles, texts);
        ViewPlan plan = new ViewPlan(template, styles);
        Tree.AddBlock(plan, 0, ElementTree.None, ElementTree.None);
        Layout = new ElementLayout(Tree);
        Layout.Update(0, _size);
        return this;
    }

    /// <summary>Left, top, width and height of an element on the view.</summary>
    public Vector4 this[int node]
    {
        get
        {
            Vector2 position = Vector2.Zero;
            Vector2 size = Tree.Sizes[node];
            for (int at = node; at != ElementTree.None; at = Tree.Parents[at])
            {
                position += Tree.Positions[at];
            }

            return new Vector4(position, size.X, size.Y);
        }
    }
}
