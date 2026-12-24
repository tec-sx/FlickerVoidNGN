using Straylight.Framework.Elements.Tests.Models;

namespace Straylight.Framework.Elements.Tests;

/// <summary>Reading views again as their files are saved, and finding the view of a model.</summary>
public sealed class ViewLibraryTests
{
    private readonly ViewScreenTestsBuilder _builder = new ViewScreenTestsBuilder();

    [Fact]
    public void ASavedViewShowsAsItIsNowWithTheModelItHad()
    {
        TestModel model = new TestModel().With("Name", "Mira");
        _builder.Build("""<Text id="name" text="{Name}"/>""", model);

        Save("Page.slview", """<Column><Text id="name" text="I am {Name}"/><Text id="more" text="More"/></Column>""");

        _builder.Text("name").Should().Be("I am Mira");
        _builder.Text("more").Should().Be("More");
        _builder.Screen.Views.Should().Equal(_builder.View);
    }

    [Fact]
    public void ASavedStyleOrComponentChangesEveryViewThatUsesIt()
    {
        _builder
            .With("Chip.slview", """<Box id="chip" class="chip"/>""")
            .With("Chip.slstyle", ".chip { size: 10; }")
            .Build("<Box><Chip/></Box>");

        Save("Chip.slstyle", ".chip { size: 30; }");
        _builder.Size("chip").X.Should().Be(30);

        Save("Chip.slview", """<Box id="chip" class="chip" height="5"/>""");
        _builder.Size("chip").Y.Should().Be(5);

        Save("Themes/Theme.slstyle", """font Rajdhani 400 "Fonts/Rajdhani-Regular.ttf"; Text { font: Rajdhani; } .chip { max-width: 20; }""");
        _builder.Size("chip").X.Should().Be(20);
    }

    [Fact]
    public void AWrongViewStaysAsItWasUntilItIsRightAgain()
    {
        _builder.Build("""<Text id="name" text="Old"/>""");

        Save("Page.slview", """<Text id="name" txet="New"/>""");
        _builder.Text("name").Should().Be("Old");
        _builder.Library.Problems.Messages.Should().ContainSingle().Which.Should().StartWith("Page.slview(1,");

        Save("Page.slview", """<Text id="name" text="New"/>""");
        _builder.Text("name").Should().Be("New");
        _builder.Library.Problems.Messages.Should().BeEmpty();
    }

    [Fact]
    public void AViewThatWasWrongFromTheStartShowsOnceItIsRight()
    {
        _builder.Build("<Text");
        _builder.Library.Problems.Messages.Should().NotBeEmpty();

        Save("Page.slview", """<Text id="name" text="New"/>""");

        _builder.Text("name").Should().Be("New");
    }

    [Fact]
    public void ASavedFileOfIconsIsReadAgain()
    {
        _builder
            .With("Icons.slicons", """<Icons name="Line" box="24"><Icon name="Dot" path="M 0 0 h 4 v 4 z"/></Icons>""")
            .WithStyle("icons \"Icons.slicons\";")
            .Build("""<Row><Icon id="dot" name="Line.Dot"/></Row>""");
        _builder.Size("dot").X.Should().Be(24);

        Save("Icons.slicons", """<Icons name="Line" box="48"><Icon name="Dot" path="M 0 0 h 4 v 4 z"/></Icons>""");

        _builder.Size("dot").X.Should().Be(48);
        _builder.Library.Problems.Messages.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Game.Pages.Gear")]
    [InlineData("Gear")]
    public void TheViewOfAModelNamesItWithItsNamespaceOrWithout(string name)
    {
        TestModel gear = new TestModel("Game.Pages.Gear").With("Name", "Boots");
        _builder
            .With("Gear.slview", $$"""<Text id="gear" model="{{name}}" text="{Name}"/>""")
            .Build("""<Box><Show model="{Shown}"/></Box>""", new TestModel().With("Shown", gear));

        _builder.Text("gear").Should().Be("Boots");
    }

    [Fact]
    public void TwoViewsOfOneModelAreTold()
    {
        TestModel gear = new TestModel("Game.Gear").With("Name", "Boots");
        _builder
            .With("A.slview", """<Text id="gear" model="Gear" text="{Name}"/>""")
            .With("B.slview", """<Text model="Gear" text="{Name}"/>""")
            .Build("""<Box><Show model="{Shown}"/></Box>""", new TestModel().With("Shown", gear));

        _builder.Text("gear").Should().Be("Boots");
        _builder.Library.Problems.Messages.Should().ContainSingle().Which.Should().Contain("A.slview and B.slview");
    }

    private void Save(string path, string text)
    {
        _builder.With(path, text);
        _builder.Library.Reload([path]);
        _builder.Update();
    }
}
