using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

using Straylight.Editor.Core.Vehicles;
using Straylight.Editor.Tests.Vehicles;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Core.Tests.Vehicles;

public sealed class VehicleReshapeTests
{
    [Fact]
    public void ALongerWheelbaseStretchesTheBodyBetweenTheAxlesAndKeepsItsEnds()
    {
        VehicleFile file = Read("SmallCar");
        Vector2 rear;
        Vector2 front;
        VehicleReshape.GetSide(file, out rear, out front);
        float wheelbase = VehicleReshape.GetWheelbase(file);
        float hood = front.X - file.Wheels.Axles[0].Z;
        float boot = file.Wheels.Axles[1].Z - rear.X;

        VehicleReshape.SetWheelbase(file, wheelbase + 0.6f);

        Vector2 rearAfter;
        Vector2 frontAfter;
        VehicleReshape.GetSide(file, out rearAfter, out frontAfter);
        VehicleReshape.GetWheelbase(file).Should().BeApproximately(wheelbase + 0.6f, 1e-3f);
        (frontAfter.X - rearAfter.X).Should().BeApproximately(front.X - rear.X + 0.6f, 0.02f);
        (frontAfter.X - file.Wheels.Axles[0].Z).Should().BeApproximately(hood, 0.02f);
        (file.Wheels.Axles[1].Z - rearAfter.X).Should().BeApproximately(boot, 0.02f);
    }

    [Fact]
    public void LargerWheelsLiftTheBody()
    {
        VehicleFile file = Read("SmallCar");
        Vector2 rear;
        Vector2 front;
        VehicleReshape.GetSide(file, out rear, out front);
        float radius = file.Wheels.Radius;
        float seat = file.Seats[0].Sit.Y;

        VehicleReshape.SetRadius(file, radius + 0.1f);

        Vector2 rearAfter;
        Vector2 frontAfter;
        VehicleReshape.GetSide(file, out rearAfter, out frontAfter);
        file.Wheels.Radius.Should().BeApproximately(radius + 0.1f, 1e-4f);
        frontAfter.Y.Should().BeGreaterThan(front.Y + 0.05f);
        file.Seats[0].Sit.Y.Should().BeGreaterThan(seat);
    }

    [Theory]
    [InlineData("SmallCar")]
    [InlineData("Van")]
    [InlineData("Truck")]
    [InlineData("Motorcycle")]
    public void AWiderOneHasItsWheelsUnderItsBody(string preset)
    {
        VehicleFile file = Read(preset);
        float width = VehicleReshape.GetWidth(file);
        float track = file.Wheels.Axles[0].HalfTrack;

        VehicleReshape.SetWidth(file, width * 1.2f);

        VehicleReshape.GetWidth(file).Should().BeApproximately(width * 1.2f, 0.03f);
        file.Wheels.Axles[0].HalfTrack.Should().BeApproximately(track * 1.2f, 0.03f);
    }

    // Measured on the test ground by the extension's own drives: the car at 50 km/h after 5.3 s, round in 10 m, leaning 3.9 degrees at
    // full speed, where its steering asks less of the tyres than they hold; the figure is at the most they hold.
    [Fact]
    public void TheFiguresOfTheSmallCarAreThoseMeasured()
    {
        VehicleFile file = Read("SmallCar");

        VehicleFigures.GetSeconds(file, 50 / VehicleFigures.KilometresAnHour).Should().BeApproximately(5.3f, 1);
        VehicleFigures.GetTurningCircle(file).Should().BeApproximately(10, 1);
        VehicleFigures.GetLean(file).Should().BeInRange(3.9f, 5.5f);
        VehicleFigures.RollsOver(file).Should().BeFalse();
    }

    private static VehicleFile Read(string preset)
    {
        string text = VehicleEditorViewModelTestsBuilder.ReadPreset(preset);
        List<string> problems = new List<string>();
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        using JsonDocument document = JsonDocument.Parse(text, options);
        VehicleFile file = VehicleFile.Read(document.RootElement, preset, problems)!;
        problems.Should().BeEmpty();
        return file;
    }
}
