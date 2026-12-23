using System.Numerics;
using Straylight.Framework.Audio;
using Straylight.Framework.Entities;
using Straylight.Tests;

namespace Straylight.Extensions.Vehicles.Tests.Sounds;

public class VehicleVoicesTests
{
    [Fact]
    public void TheEngineIsHeardFromWhenSomeoneSitsDownToDriveUntilTheyLeave()
    {
        using VehicleTableTestsBuilder builder = Car();
        EmitterTable emitters = builder.Game.Audio!.Emitters;
        emitters.Count.Should().Be(0);

        builder.SitDown();
        builder.Run(0.2f);
        Heard(builder).Should().Equal("Car Idle");

        builder.StandUp();
        builder.Run(0.2f);
        emitters.Count.Should().Be(0);
    }

    [Fact]
    public void FasterItTurnsHigherItRollsAndTheWindIsHeard()
    {
        using VehicleTableTestsBuilder builder = Car();
        builder.SitDown();
        builder.Drive(1);
        builder.Run(1);
        float slow = builder.Vehicles.Get(builder.Vehicle).Rpm;
        builder.Run(8);

        builder.Vehicles.Get(builder.Vehicle).Rpm.Should().BeGreaterThan(1500).And.NotBe(slow);
        Heard(builder).Should().Contain("Car Running").And.Contain("Tyres").And.Contain("Wind");
    }

    [Fact]
    public void LockedWheelsAreHeardSkidding()
    {
        using VehicleTableTestsBuilder builder = Car();
        builder.SitDown();
        builder.SpeedUp(14);
        builder.Drive(0, 0, 1, 1);
        builder.Run(0.5f);

        Heard(builder).Should().Contain("Skid");
    }

    [Fact]
    public void AKnockADoorAndTheHornEachTakeAVoice()
    {
        using VehicleTableTestsBuilder builder = Car();
        AudioStatistics statistics = new AudioStatistics();
        builder.Vehicles.Honk(builder.Vehicle);
        builder.Vehicles.OpenDoor(builder.Vehicle, "door.1L", true);
        builder.Vehicles.OpenDoor(builder.Vehicle, "door.1L", true);
        builder.Vehicles.Wear.Damage(builder.Vehicle, new Vector3(0, 0.5f, 1.8f), 6);
        builder.Run(0.05f);

        builder.Game.Audio!.GetStatistics(ref statistics);
        statistics.Voices.Should().Be(3);
        builder.LogText().Should().BeEmpty();
    }

    [Fact]
    public void DrivingWithSoundAllocatesNothing()
    {
        using VehicleTableTestsBuilder builder = Car();
        builder.SitDown();
        builder.Vehicles.Lamps.SetOn(builder.Vehicle, true);
        builder.Drive(1, 0.3f);
        builder.Run(3);

        long made = Allocations.Least(() => builder.Run(0.5f));

        made.Should().Be(0);
    }

    private static VehicleTableTestsBuilder Car()
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Heard().WithRoad().WithPreset("SmallCar");
        builder.Build();
        builder.Run();
        builder.Game.Audio!.SetListener(builder.Vehicle, 1);
        return builder;
    }

    private static List<string> Heard(VehicleTableTestsBuilder builder)
    {
        EmitterTable emitters = builder.Game.Audio!.Emitters;
        List<string> heard = new List<string>();
        foreach (Entity entity in emitters.Entities)
        {
            if (emitters.IsPlaying(entity))
            {
                heard.Add(Path.GetFileNameWithoutExtension(emitters.GetSound(entity)));
            }
        }

        return heard;
    }
}
