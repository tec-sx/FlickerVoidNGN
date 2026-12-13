using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Services.Tests.Logging;

public class LogTextTests
{
    [Fact]
    public void WritesNumbersTheSameInEveryLanguage()
    {
        Span<char> buffer = stackalloc char[64];
        LogText text = new LogText(buffer);

        text.Append(0.25f);
        text.Append(' ');
        text.Append(-3);
        text.Append(' ');
        text.Append(12345678901L);
        text.Append(' ');
        text.Append(2.5);
        text.Append(' ');
        text.Append(true);

        text.AsSpan().ToString().Should().Be("0.25 -3 12345678901 2.5 true");
    }

    [Fact]
    public void CutsTextThatDoesNotFit()
    {
        Span<char> buffer = stackalloc char[8];
        LogText text = new LogText(buffer);

        text.Append("Swapchain");
        text.Append(" lost");

        text.AsSpan().ToString().Should().Be("Swapchai");
    }

    [Fact]
    public void CutsANumberThatDoesNotFit()
    {
        Span<char> buffer = stackalloc char[4];
        LogText text = new LogText(buffer);

        text.Append("ab");
        text.Append(12345);

        text.AsSpan().ToString().Should().Be("ab12");
    }
}
