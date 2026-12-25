namespace Straylight.Tools.ViewGenerator.Tests;

/// <summary>What the build says of views that ask for what is not there.</summary>
public sealed class ViewAnalyzerTests
{
    private const string Models = """
        namespace Game.Pages;
        public enum Weight { Light, Heavy }
        public sealed partial class Item : ViewModel
        {
            public string Name => "";
            public Weight Weight => Weight.Light;
            public void Drop() { }
        }
        public sealed partial class Note : ViewModel { public string Words => ""; }
        public sealed partial class Bag : ViewModel
        {
            public IReadOnlyList<Item> Items { get; } = new Item[] { };
            public string[] Lines { get; } = new string[] { };
            public Item? Best => null;
            public int Count => 0;
            public bool IsOpen { get; set; }
            public float Share { get; set; }
            public string Title { get; set; } = "";
            public void Close() { }
            public void Take(Item item) { }
            public void Read(Note note) { }
        }
        """;

    private readonly ProjectTestsBuilder _project = new ProjectTestsBuilder().WithCode(Models);

    [Fact]
    public async Task AViewThatAsksForWhatIsThereIsRight()
    {
        string[] problems = await _project
            .WithFile("Themes/Theme.slstyle", "$gap: 4; .row { gap: $gap; }")
            .WithFile("Parts/Meter.slview", """<Slider value="{$value}"><Box part="track"><Box part="fill"/></Box></Slider>""")
            .WithFile("Parts/Frame.slview", """<Column><Slot/></Column>""")
            .WithFile("Parts/Thumb.slview", """<Box part="thumb"/>""")
            .WithFile("Bag.slview", """
                <Column model="Bag" class.open="{IsOpen}">
                  <Text text="{Count} things, {Best.Name}" visible="{Best.Weight == Heavy}"/>
                  <Each in="{Items}"><Button press="{^Take}" class.heavy="{Weight == Heavy}"><Text text="{Name}"/></Button></Each>
                  <Each in="{Lines}"><Text text="{.}"/></Each>
                  <Frame><Button press="{Close}"/></Frame>
                  <Meter value="{Share}"/>
                  <Slider value="{Share}"><Box part="track"/><Thumb/></Slider>
                  <Field value="{Title}" most="{Count}" accept="{Close}"><Text part="words"/><Box part="caret"/></Field>
                </Column>
                """)
            .Check();

        problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("""<Text text="{Cuont}"/>""", "Bag.slview(2,9): Bag has no 'Cuont' a view can use.")]
    [InlineData("""<Text text="{Best.Nam}"/>""", "Bag.slview(2,9): Item has no 'Nam' a view can use.")]
    [InlineData("""<Text text="{Bset.Name}"/>""", "Bag.slview(2,9): Bag has no 'Bset' a view can use.")]
    [InlineData("""<Text text="{Count.Name}"/>""", "Bag.slview(2,9): 'Count' is no view model.")]
    [InlineData("""<Each in="{Items}"><Text text="{Nam}"/></Each>""", "Bag.slview(2,28): Item has no 'Nam' a view can use.")]
    [InlineData("""<Each in="{Lines}"><Text text="{Length}"/></Each>""", "Bag.slview(2,28): string has no 'Length' a view can use.")]
    [InlineData("""<Text visible="{Best.Weight == Hevy}"/>""", "Bag.slview(2,9): Weight has no 'Hevy'.")]
    [InlineData("""<Text visible="{Count == Two}"/>""", "Bag.slview(2,9): 'Count' is a number, and 'Two' is none.")]
    [InlineData("""<Button press="{Count}"/>""", "Bag.slview(2,11): 'Count' is no method, and only one can be run.")]
    [InlineData("""<Text text="{Close}"/>""", "Bag.slview(2,9): 'Close' is a method; a view runs one by press or accept.")]
    [InlineData("""<Each in="{Count}"><Text/></Each>""", "Bag.slview(2,9): 'Count' is no list of view models or of texts.")]
    [InlineData("""<Show model="{Count}"/>""", "Bag.slview(2,9): 'Count' is no view model.")]
    [InlineData("""<Slider value="{Count}"/>""", "Bag.slview(2,11): 'Count' can't be set, and 'value' sets it.")]
    [InlineData("""<Field value="{Share}"/>""", "Bag.slview(2,10): 'Share' is no text, and a Field's value is one.")]
    [InlineData("""<Each in="{Items}"><Button press="{^Read}"/></Each>""", "Bag.slview(2,30): 'Read' takes Note, and here it is given Item.")]
    [InlineData("""<Text txet="a"/>""", "Bag.slview(2,9): a Text has no 'txet'*")]
    [InlineData("""<Chip/>""", "Bag.slview(2,4): there is no element 'Chip', nor a view Chip.slview.")]
    public async Task WhatIsWrongIsToldWithItsPlace(string content, string problem)
    {
        string[] problems = await _project.WithFile("Bag.slview", "<Box model=\"Bag\">\n  " + content + "\n</Box>").Check();

        problems.Should().ContainSingle().Which.Should().Match(problem);
    }

    [Fact]
    public async Task AModelThatIsNotThereIsTold()
    {
        string[] problems = await _project.WithFile("Bag.slview", """<Box model="Bga"/>""").Check();

        problems.Should().Equal("Bag.slview(1,2): there is no view model 'Bga'.");
    }

    [Fact]
    public async Task AMistakeInAComponentIsToldOnceHoweverManyUseIt()
    {
        string[] problems = await _project
            .WithFile("Name.slview", """<Text text="{Nam}"/>""")
            .WithFile("A.slview", """<Box model="Item"><Name/></Box>""")
            .WithFile("B.slview", """<Box model="Item"><Name/><Name/></Box>""")
            .Check();

        problems.Should().Equal("Name.slview(1,7): Item has no 'Nam' a view can use.");
    }

    [Fact]
    public async Task AMistakeInAStyleIsToldInItsFile()
    {
        string[] problems = await _project
            .WithFile("Themes/Theme.slstyle", ".row { gap: 1; }\n.row { gpa: 1; }")
            .WithFile("Bag.slview", "<Box/>")
            .Check();

        problems.Should().ContainSingle().Which.Should().StartWith("Themes/Theme.slstyle(2,8): ");
    }

    [Fact]
    public async Task AFileOfTheProjectsStandsInForTheOneOfTheSamePath()
    {
        string[] problems = await _project
            .WithFile("Bag.slview", """<Box txet="a"/>""")
            .WithFile("Bag.slview", """<Box width="1"/>""")
            .Check();

        problems.Should().BeEmpty();
    }
}
