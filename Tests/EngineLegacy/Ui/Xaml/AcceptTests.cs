namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

public sealed class AcceptTests : IDisposable
{
    private readonly AcceptTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void AcceptRunsTheCommandOfTheControlInFocusInsteadOfClickingIt()
    {
        _builder.Second.Focus();

        _builder.PressEnter();

        _builder.Runs.Should().Be(1);
        _builder.Second.IsChecked.Should().NotBe(true, "the command runs in place of the click");
    }

    [Fact]
    public void AClickOnlyClicks()
    {
        _builder.Click(_builder.First);

        _builder.Runs.Should().Be(0);
        _builder.First.IsChecked.Should().BeTrue();
    }
}
