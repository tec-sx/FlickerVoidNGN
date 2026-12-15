using AwesomeAssertions;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>The menus' Accept runs the command of the control in focus in place of what the control does; a click only clicks.</summary>
public sealed class AcceptTests
{
    [Fact]
    public void AcceptRunsTheCommandOfTheControlInFocusInsteadOfClickingIt()
    {
        using AcceptTestsBuilder builder = new AcceptTestsBuilder();
        builder.Build();
        builder.Second.Focus();

        builder.PressEnter();

        builder.Runs.Should().Be(1);
        builder.Second.IsChecked.Should().NotBe(true, "the command runs in place of the click");
    }

    [Fact]
    public void AClickOnlyClicks()
    {
        using AcceptTestsBuilder builder = new AcceptTestsBuilder();
        builder.Build();

        builder.Click(builder.First);

        builder.Runs.Should().Be(0);
        builder.First.IsChecked.Should().BeTrue();
    }
}
