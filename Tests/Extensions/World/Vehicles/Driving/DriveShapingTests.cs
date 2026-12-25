using Straylight.Extensions.Vehicles.Driving;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Extensions.Vehicles.Tests.Driving;

public class DriveShapingTests
{
    private const float Dt = 1f / 60;

    private readonly VehicleDrive _drive = new VehicleDrive { TopSpeed = 25, ReverseSpeed = 7.5f, SteerSpeed = 14, SteerSeconds = 0.8f, EngineBrake = 0.06f };

    [Fact]
    public void TheWheelsTurnFromLockToLockInTheSecondsOfTheFile()
    {
        float steer = -1;
        int frames = 0;
        while (steer < 1)
        {
            steer = DriveShaping.Steer(steer, 1, 0, _drive, Dt);
            frames++;
        }

        (frames * Dt).Should().BeApproximately(0.8f, 0.02f);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(5, 0.992f)]
    [InlineData(14, 0.707f)]
    [InlineData(-14, 0.707f)]
    [InlineData(25, 0.299f)]
    public void TheFasterItGoesTheLessTheyTurn(float speed, float share)
    {
        float steer = 0;
        for (int i = 0; i < 120; i++)
        {
            steer = DriveShaping.Steer(steer, 1, speed, _drive, Dt);
        }

        steer.Should().BeApproximately(share, 0.002f);
    }

    [Theory]
    [InlineData(-1, 10, 0, 1)]
    [InlineData(-0.5f, 10, 0, 0.5f)]
    [InlineData(1, -3, 0, 1)]
    [InlineData(-1, 0.4f, -1, 0)]
    [InlineData(1, -0.4f, 1, 0)]
    public void PullingAgainstTheWayItRollsBrakesFirst(float asked, float speed, float throttle, float brake)
    {
        VehicleControls shaped = Shape(asked, speed);

        shaped.Throttle.Should().Be(throttle);
        shaped.Brake.Should().Be(brake);
    }

    [Theory]
    [InlineData(1, 20, 1)]
    [InlineData(1, 24.25f, 0.5f)]
    [InlineData(1, 25, 0)]
    [InlineData(1, 30, 0)]
    [InlineData(-1, -6.75f, -0.5f)]
    [InlineData(-1, -8, 0)]
    public void ThePullFadesAtTheTopSpeed(float asked, float speed, float throttle)
    {
        Shape(asked, speed).Throttle.Should().BeApproximately(throttle, 1e-5f);
    }

    [Theory]
    [InlineData(1, 25, 0)]
    [InlineData(1, 25.75f, 0.5f)]
    [InlineData(-1, -8.25f, 0.5f)]
    [InlineData(-1, -20, 1)]
    [InlineData(0, 25.75f, 0.5f)]
    [InlineData(0, -8.25f, 0.5f)]
    public void PastItsTopSpeedTheEngineHoldsItBack(float asked, float speed, float brake)
    {
        VehicleControls shaped = Shape(asked, speed);

        shaped.Throttle.Should().Be(0);
        shaped.Brake.Should().BeApproximately(MathF.Max(brake, asked == 0 ? 0.06f : 0), 1e-5f);
    }

    [Theory]
    [InlineData(1, 10, 0, false)]
    [InlineData(1, 30, 0, false)]
    [InlineData(-1, -10, 0, false)]
    [InlineData(0, 10, 0, false)]
    [InlineData(0, 30, 0, false)]
    [InlineData(1, 10, 0.2f, true)]
    [InlineData(-1, 10, 0, true)]
    [InlineData(1, -3, 0, true)]
    [InlineData(0, 0.1f, 0, true)]
    [InlineData(1, 0.1f, 0, false)]
    public void TheDriverBrakesAndNotTheEngine(float throttle, float speed, float brake, bool expected)
    {
        VehicleControls asked = new VehicleControls { Throttle = throttle, Brake = brake };

        DriveShaping.IsBraking(in asked, speed).Should().Be(expected);
    }

    [Fact]
    public void WithNothingPressedTheEngineBrakesAndHoldsWhatStands()
    {
        VehicleControls rolling = Shape(0, 10);
        rolling.Brake.Should().Be(0.06f);
        rolling.HandBrake.Should().Be(0);

        VehicleControls standing = Shape(0, 0.1f);
        standing.Brake.Should().Be(1);
        standing.HandBrake.Should().Be(1);
    }

    [Fact]
    public void TheDriversOwnBrakesAreKept()
    {
        VehicleControls asked = new VehicleControls { Throttle = 0.4f, Brake = 0.7f, HandBrake = 1 };

        VehicleControls shaped = DriveShaping.Shape(in asked, 10, _drive);

        shaped.Throttle.Should().Be(0.4f);
        shaped.Brake.Should().Be(0.7f);
        shaped.HandBrake.Should().Be(1);
    }

    [Fact]
    public void LeftAloneItRollsOutAndThenStandsOnEveryBrake()
    {
        VehicleControls rolling = DriveShaping.RollOut(-3);
        rolling.Brake.Should().Be(0.5f);
        rolling.HandBrake.Should().Be(0);

        VehicleControls standing = DriveShaping.RollOut(0.1f);
        standing.Brake.Should().Be(1);
        standing.HandBrake.Should().Be(1);
    }

    private VehicleControls Shape(float throttle, float speed)
    {
        VehicleControls asked = new VehicleControls { Throttle = throttle };
        return DriveShaping.Shape(in asked, speed, _drive);
    }
}
