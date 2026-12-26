using System.Linq;
using System.Globalization;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Framework.Elements.Tests.Templates;

/// <summary>A view's file becomes a list of elements with their models and rules found.</summary>
public sealed class TemplateBuilderTests
{
    private readonly MemoryFiles _files = new MemoryFiles();

    [Fact]
    public void ElementsStandInTheOrderWritten()
    {
        ViewTemplate view = Build("""<Row model="Game.Hud"><Text text="A"/><Column><Box/></Column><Icon name="Lock"/></Row>""");

        view.Model.Should().Be("Game.Hud");
        view.Nodes.Select(node => node.Element.Name).Should().Equal("Row", "Text", "Column", "Box", "Icon");
        view.Nodes.Select(node => node.Parent).Should().Equal(-1, 0, 0, 2, 0);
        view.Nodes.Select(node => node.End).Should().Equal(5, 2, 4, 4, 5);
        view.Nodes[0].Layout.Should().Be(StyleLayoutType.Row);
        view.Nodes[1].Find(ElementAttributeType.Text).Should().Be("A");
    }

    [Fact]
    public void ValuesAreReadFromTheModelThatHasThem()
    {
        ViewTemplate view = Build("""<Column><Text text="{Prompt.Title}: {Prompt.Kind}"/><Text text="{Name}" visible="{!Prompt.IsOff}"/></Column>""");

        view.Scopes.Should().HaveCount(2, "the prompt is one model however often it is named");
        view.Scopes[1].Parent.Should().Be(0);
        view.Scopes[1].Property.Should().Be("Prompt");
        view.Scopes[0].Bindings.Should().ContainSingle().Which.Parts[0].Property.Should().Be("Name");
        view.Scopes[1].Bindings.Should().HaveCount(2);
        view.Scopes[1].Bindings[0].Parts.Select(part => part.Words ?? part.Property).Should().Equal("Title", ": ", "Kind");
        view.Scopes[1].Bindings[1].Property.Should().Be(StylePropertyType.Visible);
        view.Scopes[1].Bindings[1].Parts[0].Test.Should().Be(BindingTestType.IsEmpty);
        view.Nodes[2].BoundStyles.Should().ContainSingle();
    }

    [Fact]
    public void WhatLiesInAnEachReadsItsItems()
    {
        ViewTemplate view = Build("""<Column><Each in="{Offers}"><Row><Text text="{Name}"/><Each in="{Keys}"><Text text="{.}" class.off="{^IsOff}" color="{^^Tint}"/></Each></Row></Each></Column>""");

        TemplateNode offers = view.Nodes[1];
        offers.Type.Should().Be(ElementType.Each);
        view.Scopes[offers.ItemScope].Items.Should().Be(1);
        view.Scopes[offers.ItemScope].Parent.Should().Be(0);
        TemplateNode keys = view.Nodes[4];
        view.Scopes[keys.ItemScope].Parent.Should().Be(offers.ItemScope);
        view.Scopes[keys.ItemScope].Bindings.Should().ContainSingle().Which.Parts[0].Property.Should().BeNull();
        view.Scopes[offers.ItemScope].Bindings.Select(binding => binding.Parts[0].Property).Should().Equal("Name", "Keys", "IsOff");
        view.Scopes[0].Bindings.Select(binding => binding.Parts[0].Property).Should().Equal("Offers", "Tint");
    }

    [Fact]
    public void AViewIsUsedAsAnElementByItsFilesName()
    {
        _files.With("Parts/Tab.slview", """<Button class="tab"><Text class="label" text="{$label}"/><Text visible="{$number}" text="{$number}"/><Slot/></Button>""");

        ViewTemplate view = Build("""<Row><Each in="{Pages}"><Tab label="{Text}!" class="wide" width="170" checked="{IsSelected}" press="{Select}"><Icon name="{^Sign}"/></Tab></Each></Row>""");

        view.Files.Should().Equal("View.slview", "Parts/Tab.slview");
        view.Nodes.Select(node => node.Element.Name).Should().Equal("Row", "Each", "Button", "Text", "Text", "Icon");
        TemplateNode tab = view.Nodes[2];
        tab.Element.Name.Should().Be("Button");
        tab.Uses.Select(use => use.Name).Should().Equal("Tab");
        tab.Classes.Should().Equal("tab", "wide");
        tab.Steps.Should().ContainSingle().Which.Values[0].Number.Should().Be(170);
        TemplateScope item = view.Scopes[view.Nodes[1].ItemScope];
        item.Bindings.Select(binding => binding.Attribute).Should().Equal(ElementAttributeType.Checked, ElementAttributeType.Press, ElementAttributeType.Text);
        view.Nodes[4].Steps.Should().ContainSingle("what is not given is nothing, which is known already").Which.Values[0].Word.Should().Be(0);
        view.Scopes[0].Bindings.Select(binding => binding.Parts[0].Property).Should().Equal("Pages", "Sign");
    }

    [Theory]
    [InlineData("{IsOn}", BindingTestType.IsEmpty)]
    [InlineData("{!IsOn}", BindingTestType.IsGiven)]
    [InlineData("{Kind == Person}", BindingTestType.IsOther)]
    public void AQuestionCanBeAskedOfWhatIsGiven(string given, BindingTestType test)
    {
        _files.With("Mark.slview", """<Box visible="{!$on}"/>""");

        ViewTemplate view = Build($"""<Row><Mark on="{given}"/></Row>""");

        view.Scopes[0].Bindings.Should().ContainSingle().Which.Parts[0].Test.Should().Be(test);
    }

    [Fact]
    public void WordsGivenAreAnsweredAtOnce()
    {
        _files.With("Mark.slview", """<Box visible="{$kind == Person}" class.big="{$kind}" fill="{$fill}"/>""").With("View.slstyle", "$sun: #fff;");

        ViewTemplate view = Build("""<Row><Mark kind="Person" fill="$sun"/></Row>""");

        view.Scopes[0].Bindings.Should().BeEmpty();
        view.Nodes[1].Classes.Should().Equal("big");
        view.Nodes[1].Steps[0].Values[0].Word.Should().Be(1);
        view.Nodes[1].Steps[1].Values[0].Color.Should().Be(0xFFFFFFFF, "a variable is read where it was written");
    }

    [Fact]
    public void AComponentCanBeOutermostInAnother()
    {
        _files.With("Quiet.slview", """<Button><Text text="{$label}"/></Button>""").With("Cancel.slview", """<Quiet label="@Menu.No" class="cancel"/>""");

        ViewTemplate view = Build("""<Row><Cancel press="{Decline}" class="last"/></Row>""");

        view.Nodes[1].Uses.Select(use => use.Name).Should().Equal("Quiet", "Cancel");
        view.Nodes[1].Classes.Should().Equal("cancel", "last");
        view.Nodes[2].Find(ElementAttributeType.Text).Should().Be("@Menu.No");
        view.Scopes[0].Bindings.Should().ContainSingle().Which.Node.Should().Be(1);
    }

    [Fact]
    public void WhatTheUserSaysReplacesWhatTheComponentSays()
    {
        _files.With("Mark.slview", """<Button press="{One}" enabled="{IsOn}"/>""");

        ViewTemplate view = Build("""<Row><Mark press="{Two}" enabled="false"/></Row>""");

        view.Scopes[0].Bindings.Should().ContainSingle().Which.Parts[0].Property.Should().Be("Two");
        view.Nodes[1].Find(ElementAttributeType.Enabled).Should().Be("false");
    }

    [Fact]
    public void RulesFindTheirElementsAndWhatTheyNeed()
    {
        _files.With("View.slstyle", ".label { color: black; } .tab { width: 170; :focus, :checked { .label { color: white; } } } Row Text { x: 1; } .other .label { x: 2; }");

        ViewTemplate view = Build("""<Row><Button class="tab"><Text class="label"/></Button></Row>""");

        Describe(view, 1).Should().Equal("Width");
        Describe(view, 2).Should().Equal("Color", "Color when 1:Focus", "Color when 1:Checked", "X");
        view.Nodes[1].Watched.Should().Be(ElementStates.Focus | ElementStates.Checked);
        view.Nodes[1].IsWatchedFromInside.Should().BeTrue();
        view.Nodes[2].Watched.Should().Be(ElementStates.None);
    }

    [Theory]
    [InlineData(".cell:checked .ticks { hidden: false; }\n.ticks { hidden: true; }", 1, "*this 'hidden' never shows: line 2 says it again*")]
    [InlineData(".key.off { color: white; }\n.key { color: black; }", 1, "*'color' never shows*")]
    [InlineData(".a { gap: 1; }\nRow.a:hover Box .b { width: 1; }\n.a .b { size: 2; }", 2, "*'width' never shows*")]
    public void ARuleThatNeverShowsIsTold(string style, int line, string problem)
    {
        _files.With("View.slstyle", style);

        Action building = () => Build("<Row/>");

        building.Should().Throw<MarkupException>().WithMessage(problem).Which.Line.Should().Be(line);
    }

    [Theory]
    [InlineData(".a:hover { line: white; } .a { line: 1; }")]
    [InlineData(".a:hover { align: left; } .a { align: top; }")]
    [InlineData(".a:hover { x: 1; } .a:focus { x: 2; }")]
    [InlineData(".a .b { x: 1; } .b .a { x: 2; }")]
    [InlineData(".a, .b { x: 1; } .a { x: 2; }")]
    [InlineData(".b .a:hover { x: 1; } .c .a { x: 2; }")]
    public void ARuleThatCanShowIsNotTold(string style)
    {
        _files.With("View.slstyle", style);

        Build("<Row/>").Nodes.Should().ContainSingle();
    }

    [Fact]
    public void ARuleHoldsThroughAnyElementAroundThatFits()
    {
        _files.With("View.slstyle", ".box:hover .box { x: 1; }");

        ViewTemplate view = Build("""<Box class="box"><Box class="box"><Box class="box"/></Box></Box>""");

        Describe(view, 2).Should().Equal("X when 1:Hover", "X when 0:Hover");
    }

    [Fact]
    public void AClassThatComesAndGoesIsAsked()
    {
        _files.With("View.slstyle", ".key.off { color: white; } .row.off .key { x: 1; }");

        ViewTemplate view = Build("""<Row class="row" class.off="{IsOff}"><Text class="key" class.off="{IsWeak}" class.on="{IsOn}"/></Row>""");

        ElementStates off = view.Nodes[0].TimedClasses["off"];
        off.Should().Be(ElementStates.FirstClass);
        view.Nodes[1].TimedClasses["on"].Should().NotBe(off);
        Describe(view, 1).Should().Equal("Color when 1:" + off, "X when 0:" + off);
    }

    [Fact]
    public void TheThemeSpeaksFirstThenTheComponentThenItsUserThenTheTag()
    {
        _files
            .With("Themes/Theme.slstyle", "$gap: 1; .mark { gap: $gap; }")
            .With("Themes/Game.slstyle", "$gap: 9; .mark { gap: 2; }")
            .With("Mark.slview", """<Row class="mark"/>""")
            .With("Mark.slstyle", ".mark { gap: 3; }")
            .With("View.slstyle", ".mark { gap: 4; }");

        ViewTemplate view = Build("""<Row><Mark gap="5"/></Row>""");

        view.Nodes[1].Steps.Select(step => step.Values[0].Number).Should().Equal(9, 2, 3, 4, 5);
    }

    [Fact]
    public void AComponentsStyleSpeaksOnlyOfWhatItsFileMakes()
    {
        _files
            .With("Card.slview", """<Column class="card"><Text class="title"/><Slot/></Column>""")
            .With("Card.slstyle", ".title { x: 1; } .card .title { x: 2; }");

        ViewTemplate view = Build("""<Column class="card"><Text class="title"/><Card><Text class="title"/></Card></Column>""");

        view.Nodes[1].Steps.Should().BeEmpty();
        view.Nodes[3].Steps.Should().HaveCount(2);
        view.Nodes[4].Steps.Should().BeEmpty("what a slot holds is its user's");
    }

    [Fact]
    public void AStyleReachesOnlyTheOutermostElementOfAComponentItsFileUses()
    {
        _files
            .With("Card.slview", """<Column><Text class="title"/><Box class="inside"><Slot/></Box></Column>""")
            .With("Pair.slview", """<Card class="pair"/>""")
            .With("View.slstyle", ".title { x: 1; } Card { x: 2; } .pair { x: 3; } .card .title { x: 4; } .inside .title { x: 5; }");

        ViewTemplate view = Build("""<Row><Card class="card"><Text class="title"/></Card><Pair class="card"/></Row>""");

        view.Nodes[1].Steps.Should().ContainSingle("a Card");
        view.Nodes[2].Steps.Should().BeEmpty("it is the Card's own title");
        view.Nodes[4].Steps.Should().HaveCount(2, "the title in the slot is the view's, and that it lies in the Card's Box is not");
        view.Nodes[5].Steps.Should().HaveCount(2, "a Pair is a Card outermost, with the class its file gives it");
    }

    [Theory]
    [InlineData("""<Box><Hud/></Box>""", "View.slview(1,7): *no element 'Hud', nor a view Hud.slview*")]
    [InlineData("""<Box txet="a"/>""", "View.slview(1,6): *a Box has no 'txet'*")]
    [InlineData("""<Box text="a"/>""", "*a Box has no 'text'*")]
    [InlineData("""<Box width="wide"/>""", "View.slview(1,6): *is no width*")]
    [InlineData("""<Box class="{Look}"/>""", "*class.off*")]
    [InlineData("""<Box fill="$sun"/>""", "*no variable '$sun'*")]
    [InlineData("""<Text text="a"><Box/></Text>""", "*a Text holds nothing*")]
    [InlineData("""<Each in="{Items}"><Box/></Each>""", "*a view is one element*")]
    [InlineData("""<Box><Each><Box/></Each></Box>""", "*names no list*")]
    [InlineData("""<Button press="take"/>""", "*such as {Take}*")]
    [InlineData("""<Box visible="yes"/>""", "*neither true nor false*")]
    [InlineData("""<Button enabled="yes"/>""", "*neither true nor false*")]
    [InlineData("""<Box><Slot/></Box>""", "*inside a view that others use*")]
    [InlineData("""<Text text="{$label}"/>""", "*this one is shown by itself*")]
    [InlineData("""<Text text="{^Name}"/>""", "*there is no Each here*")]
    [InlineData("""<Box width="{A}{B}"/>""", "*takes one value*")]
    [InlineData("""<Box><Ring/></Box>""", "Ring.slview(1,7): *'Ring' lies in itself*")]
    [InlineData("""<Box><Mark words="a"/></Box>""", "View.slview(1,12): *has no 'words'*")]
    public void WhatIsWrongIsToldWithItsPlace(string text, string problem)
    {
        _files.With("Ring.slview", "<Box><Ring/></Box>").With("Mark.slview", """<Text text="{$label}"/>""");

        Action building = () => Build(text);

        building.Should().Throw<MarkupException>().WithMessage(problem);
    }

    private ViewTemplate Build(string text)
    {
        _files.With("View.slview", text);
        return TemplateBuilder.Build(_files, "View.slview");
    }

    private static List<string> Describe(ViewTemplate view, int node)
    {
        List<string> steps = new List<string>();
        foreach (StyleStep step in view.Nodes[node].Steps)
        {
            string words = string.Join(" ", step.Values.Select(value => value.Property));
            if (step.Needs.Length > 0)
            {
                words += " when " + string.Join(" ", step.Needs.Select(need => need.Node.ToString(CultureInfo.InvariantCulture) + ":" + need.States));
            }

            steps.Add(words);
        }

        return steps;
    }
}
