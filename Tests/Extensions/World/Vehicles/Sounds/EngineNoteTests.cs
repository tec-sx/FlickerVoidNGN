using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Sounds;

namespace Straylight.Extensions.Vehicles.Tests.Sounds;

public class EngineNoteTests
{
    private readonly VehicleDrive _drive = new VehicleDrive { Idle = 900, Redline = 6000, TopSpeed = 25 };

    [Fact]
    public void ItTurnsOverStandingStillAndRisesWithAPull()
    {
        EngineNote.Find(0, 0, _drive, 4).Should().Be(900);
        EngineNote.Find(0, 1, _drive, 4).Should().BeGreaterThan(1200);
    }

    [Fact]
    public void TheNoteFallsBackOnceForEachGearChanged()
    {
        int falls = 0;
        float before = 0;
        for (int i = 0; i <= 250; i++)
        {
            float note = EngineNote.Find(i * 0.1f, 0, _drive, 4);
            note.Should().BeInRange(900, 6000 * 0.86f);
            if (note < before)
            {
                falls++;
            }

            before = note;
        }

        falls.Should().Be(3);
    }

    [Theory]
    [InlineData(500, 0)]
    [InlineData(900, 0)]
    [InlineData(2050, 0.5f)]
    [InlineData(6000, 1)]
    public void TheTwoLoopsShareTheNote(float rpm, float blend)
    {
        VehicleSounds sounds = new VehicleSounds { IdleRpm = 900, RunningRpm = 3200 };

        EngineNote.Blend(rpm, sounds).Should().BeApproximately(blend, 0.001f);
    }
}
