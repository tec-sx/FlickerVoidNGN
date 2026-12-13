using Straylight.Engine.Managers.Graphics.Windowing;

namespace Straylight.Engine.Managers.Graphics.Tests;

public sealed class WindowSizeTests
{
    [Theory]
    [InlineData("1920x1080", 1920, 1080)]
    [InlineData("1280 X 720", 1280, 720)]
    [InlineData("800×600", 800, 600)]
    public void ReadsASizeAsSettingsWriteIt(string text, int width, int height)
    {
        bool read = WindowSize.TryParse(text, out WindowSize size);

        read.Should().BeTrue();
        size.Should().Be(new WindowSize(width, height));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1920")]
    [InlineData("0x1080")]
    [InlineData("-5x10")]
    [InlineData("widexhigh")]
    public void RefusesWhatIsNoSize(string text)
    {
        bool read = WindowSize.TryParse(text, out WindowSize size);

        read.Should().BeFalse();
        size.Should().Be(default(WindowSize));
    }

    [Fact]
    public void WritesItselfAsItIsRead()
    {
        string text = new WindowSize(2560, 1440).ToString();

        text.Should().Be("2560x1440");
    }
}
