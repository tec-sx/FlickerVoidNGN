using Straylight.Editor.Core.Setups.Live;

namespace Straylight.Editor.Core.Tests.Setups.Live;

public sealed class LiveMachineTests
{
    [Theory]
    [InlineData("Idle.slclip", "Idle")]
    [InlineData("Clips/Fox/Walk.slclip", "Walk")]
    [InlineData("Idle_Wary", "Idle_Wary")]
    public void ShowsAFileByItsNameAndAVariationByItsOwn(string playing, string shown)
    {
        LiveMachine machine = new LiveMachine("FullBody", "Move", playing, 0, false);

        machine.Shown.Should().Be(shown);
    }
}
