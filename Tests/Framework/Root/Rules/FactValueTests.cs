using System.Text.Json;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Rules;

public class FactValueTests
{
    [Fact]
    public void ReadsEachKindAsTheOthers()
    {
        FactValue truth = FactValue.From(true);
        FactValue whole = FactValue.From(-3);
        FactValue number = FactValue.From(2.75f);

        truth.AsInt.Should().Be(1);
        truth.AsNumber.Should().Be(1f);
        whole.AsNumber.Should().Be(-3f);
        whole.AsBool.Should().BeTrue();
        number.AsInt.Should().Be(2);
        number.AsNumber.Should().Be(2.75f);
        number.AsTag.Should().Be(Tag.None);
        FactValue.None.AsBool.Should().BeFalse();
    }

    [Fact]
    public void ValuesOfDifferentKindsAreNotEqual()
    {
        FactValue.From(1).Should().NotBe(FactValue.From(true));
        (FactValue.From(1) == FactValue.From(1)).Should().BeTrue();
        (FactValue.From(0) != FactValue.None).Should().BeTrue();
    }

    [Theory]
    [InlineData("true", FactKindType.Bool, 1f)]
    [InlineData("false", FactKindType.Bool, 0f)]
    [InlineData("4", FactKindType.Int, 4f)]
    [InlineData("1.5", FactKindType.Number, 1.5f)]
    [InlineData("null", FactKindType.None, 0f)]
    public void ReadsAValueAsFilesWriteIt(string json, FactKindType kind, float number)
    {
        TagRegistry tags = new TagRegistry();
        using JsonDocument document = JsonDocument.Parse(json);

        FactValue value = FactValue.Read(document.RootElement, tags);

        value.Kind.Should().Be(kind);
        value.AsNumber.Should().Be(number);
    }

    [Fact]
    public void ReadsATagByItsName()
    {
        TagRegistry tags = new TagRegistry();
        Tag rain = tags.Declare("Weather.Rain");
        using JsonDocument document = JsonDocument.Parse("\"Weather.Rain\"");

        FactValue value = FactValue.Read(document.RootElement, tags);

        value.Kind.Should().Be(FactKindType.Tag);
        value.AsTag.Should().Be(rain);
    }
}
