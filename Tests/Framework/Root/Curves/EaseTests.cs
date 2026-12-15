using Straylight.Framework.Curves;

namespace Straylight.Framework.Tests.Curves;

public sealed class EaseTests
{
    [Fact]
    public void AnEaseTurnsAShareOfTheTimeIntoAShareOfTheWay()
    {
        Ease.Apply(EaseType.Linear, 0.25f).Should().Be(0.25f);
        Ease.Apply(EaseType.EaseIn, 0.5f).Should().Be(0.25f);
        Ease.Apply(EaseType.EaseOut, 0.5f).Should().Be(0.75f);
        Ease.Apply(EaseType.EaseInOut, 0.5f).Should().Be(0.5f);
        Ease.Apply(EaseType.EaseInOut, 0.25f).Should().BeLessThan(0.25f, "it starts slowly");
    }

    [Fact]
    public void EveryEaseStartsAtNothingAndEndsAtTheWholeWayHeldOutside()
    {
        EaseType[] eases = new EaseType[] { EaseType.Linear, EaseType.EaseIn, EaseType.EaseOut, EaseType.EaseInOut };
        for (int i = 0; i < eases.Length; i++)
        {
            Ease.Apply(eases[i], 0).Should().Be(0);
            Ease.Apply(eases[i], 1).Should().Be(1);
            Ease.Apply(eases[i], -3).Should().Be(0);
            Ease.Apply(eases[i], 7).Should().Be(1);
        }
    }

    [Fact]
    public void EasesAreNamedInFilesAsTheyReadAndUnknownNamesAreRefused()
    {
        EaseType ease;
        Ease.TryParse("easeInOut", out ease).Should().BeTrue();
        ease.Should().Be(EaseType.EaseInOut);
        Ease.TryParse("linear", out ease).Should().BeTrue();
        ease.Should().Be(EaseType.Linear);
        Ease.TryParse("bouncy", out ease).Should().BeFalse();
        Ease.GetName(EaseType.EaseOut).Should().Be("easeOut");
    }
}
