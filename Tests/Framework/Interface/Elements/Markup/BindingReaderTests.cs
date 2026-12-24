using Straylight.Framework.Elements.Markup;

namespace Straylight.Framework.Elements.Tests.Markup;

/// <summary>What stands between braces is read from the view model; all else is words.</summary>
public sealed class BindingReaderTests
{
    [Fact]
    public void WordsAreOnePart()
    {
        List<BindingPart> parts = Read("just words");

        parts.Should().ContainSingle();
        parts[0].IsBinding.Should().BeFalse();
        parts[0].Words.Should().Be("just words");
    }

    [Fact]
    public void AnEmptyValueIsEmptyWords()
    {
        Read("").Should().ContainSingle().Which.Words.Should().BeEmpty();
    }

    [Fact]
    public void AValueNamesItsWayThroughTheModels()
    {
        BindingPart part = One("{Prompt.Title}");

        part.IsBinding.Should().BeTrue();
        part.Names.Should().Equal("Prompt", "Title");
        part.Test.Should().Be(BindingTestType.None);
    }

    [Fact]
    public void WordsAndValuesFollowEachOther()
    {
        List<BindingPart> parts = Read("{Quantity} / {Limit} kg");

        parts.Should().HaveCount(4);
        parts[0].Names.Should().Equal("Quantity");
        parts[1].Words.Should().Be(" / ");
        parts[2].Names.Should().Equal("Limit");
        parts[3].Words.Should().Be(" kg");
        parts[2].Start.Should().Be(13);
    }

    [Fact]
    public void ABraceWrittenTwiceIsItself()
    {
        Read("{{Name}}").Should().ContainSingle().Which.Words.Should().Be("{Name}");
    }

    [Theory]
    [InlineData("{!IsLocked}", BindingTestType.IsEmpty, null)]
    [InlineData("{Kind == Person}", BindingTestType.IsEqual, "Person")]
    [InlineData("{Kind != Person}", BindingTestType.IsOther, "Person")]
    public void AValueCanBeAsked(string text, BindingTestType test, string? compared)
    {
        BindingPart part = One(text);

        part.Names.Should().ContainSingle();
        part.Test.Should().Be(test);
        part.Compared.Should().Be(compared);
    }

    [Fact]
    public void ANumberCanSayHowItIsWritten()
    {
        BindingPart part = One("{Speed:0.0}");

        part.Names.Should().Equal("Speed");
        part.Format.Should().Be("0.0");
    }

    [Fact]
    public void TheItemItselfIsAPoint()
    {
        One("{.}").Names.Should().BeEmpty();
    }

    [Fact]
    public void ACaretGoesOutOfTheList()
    {
        BindingPart part = One("{^^Map.Zoom}");

        part.Outward.Should().Be(2);
        part.Names.Should().Equal("Map", "Zoom");
    }

    [Theory]
    [InlineData("{$label}", "label", 0)]
    [InlineData("{$item.Name}", "item", 1)]
    [InlineData("{!$is-off}", "is-off", 0)]
    public void ADollarNamesWhatTheComponentIsGiven(string text, string parameter, int names)
    {
        BindingPart part = One(text);

        part.Parameter.Should().Be(parameter);
        part.Names.Should().HaveCount(names);
    }

    [Theory]
    [InlineData("{Name", "*never closed*")]
    [InlineData("Name}", "*closes nothing*")]
    [InlineData("{}", "*names no value*")]
    [InlineData("{Some name}", "*names no value*")]
    [InlineData("{Prompt..Title}", "*names no value*")]
    [InlineData("{Kind == }", "*compares with nothing*")]
    [InlineData("{!Kind == Person}", "*two things at once*")]
    public void WhatIsWrongIsTold(string text, string problem)
    {
        Action reading = () => Read(text);

        reading.Should().Throw<MarkupException>().WithMessage("Hud.slview(3,7): " + problem);
    }

    private static BindingPart One(string text)
    {
        return Read(text).Should().ContainSingle().Which;
    }

    private static List<BindingPart> Read(string text)
    {
        return BindingReader.Read(new MarkupAttribute("Hud.slview", "text", text, 3, 7));
    }
}
