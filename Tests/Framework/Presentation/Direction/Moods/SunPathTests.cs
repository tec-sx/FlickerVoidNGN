using System;
using System.Numerics;
using Straylight.Framework.Presentation.Direction.Moods;

namespace Straylight.Framework.Presentation.Direction.Tests.Moods;

public sealed class SunPathTests
{
    [Fact]
    public void TheSunAtNoonOnAnEquinoxAtTheEquatorShinesStraightDown()
    {
        SunPath path = new SunPath(0, 0, 0);
        MoodSample mood = MoodSample.CreateDefaults();

        path.Apply(0, 12, mood);

        mood.GetVector(MoodValues.SunDirection).Y.Should().BeApproximately(-1, 1e-5f);
        path.TowardSun(18).Y.Should().BeApproximately(0, 1e-5f, "it sets at six");
        path.TowardSun(18).X.Should().BeApproximately(-1, 1e-5f, "in the west, with north toward -Z");
        path.TowardSun(6).X.Should().BeApproximately(1, 1e-5f);
        path.TowardMoon(0, 12).Y.Should().BeApproximately(1, 1e-4f, "a new moon stands beside the sun");
        Vector3 fullMoon = path.TowardMoon(15, 0);
        fullMoon.Y.Should().BeGreaterThan(0.99f, "a full moon is high at midnight");
    }

    [Fact]
    public void NorthTurnsTheSunsPathAndThePoleStandsAsHighAsTheLatitude()
    {
        SunPath turned = new SunPath(45, 90, 0);

        turned.TowardSun(6).Z.Should().BeApproximately(1, 1e-5f, "north turned to +X puts the east at +Z");
        turned.Pole.Y.Should().BeApproximately(MathF.Sin(MathF.PI / 4), 1e-5f);
        turned.Pole.X.Should().BeApproximately(MathF.Cos(MathF.PI / 4), 1e-5f);
    }
}
