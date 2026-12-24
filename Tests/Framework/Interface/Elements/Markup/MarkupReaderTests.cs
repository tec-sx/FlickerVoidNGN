using Straylight.Framework.Elements.Markup;

namespace Straylight.Framework.Elements.Tests.Markup;

/// <summary>A view's file is read into its elements, each knowing where it stood.</summary>
public sealed class MarkupReaderTests
{
    [Fact]
    public void ElementsAttributesAndPlacesAreRead()
    {
        MarkupElement root = MarkupReader.Read(
            """
            <!-- a remark -->
            <Column class="list">
              <Text text="A &amp; B"/>
              <Box/>
            </Column>
            """,
            "List.slview");

        root.Name.Should().Be("Column");
        root.Find("class")!.Value.Should().Be("list");
        root.Find("width").Should().BeNull();
        root.Children.Should().HaveCount(2);
        MarkupElement text = root.Children[0];
        text.Line.Should().Be(3);
        text.Column.Should().Be(4);
        MarkupAttribute words = text.Attributes.Should().ContainSingle().Which;
        words.Value.Should().Be("A & B");
        words.Line.Should().Be(3);
        words.Column.Should().Be(9);
    }

    [Theory]
    [InlineData("<Box>\n  <Text>\n</Box>", 3)]
    [InlineData("<Box>\n words</Box>", 2)]
    [InlineData("", 1)]
    [InlineData("<Box a=\"1\" a=\"2\"/>", 1)]
    [InlineData("<Box/><Box/>", 1)]
    public void WhatIsWrongIsToldWithItsLine(string text, int line)
    {
        Action reading = () => MarkupReader.Read(text, "List.slview");

        MarkupException problem = reading.Should().Throw<MarkupException>().Which;
        problem.Line.Should().Be(line);
        problem.Path.Should().Be("List.slview");
        problem.Problem.Should().NotContain(" Line ", "the message says the place once");
    }
}
